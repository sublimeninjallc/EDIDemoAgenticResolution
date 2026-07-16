using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Resilience;
using Xunit;

namespace TrueCommerce.Api.Tests.Services;

public class TriageServiceTests : IDisposable
{
    private readonly Mock<IResolutionAgentProvider> _mockProvider;
    private readonly Mock<IErrorClassifier> _mockClassifier;
    private readonly OperationalCatalog _catalog;
    private readonly EventsTriageService _service;
    private readonly TrueCommerceDbContext _dbContext;
    private readonly Mock<ILogger<RetryPolicy>> _mockRetryLogger;
    private readonly Mock<ILogger<PersistenceFailureHandler>> _mockFailureLogger;
    private readonly Mock<ILogger<DatabaseOperationLogger>> _mockDbLogger;
    private readonly RetryPolicy _retryPolicy;
    private readonly PersistenceFailureHandler _failureHandler;
    private readonly DatabaseOperationLogger _dbOperationLogger;
    private readonly AuditLogService _auditLogService;

    public TriageServiceTests()
    {
        _mockProvider = new Mock<IResolutionAgentProvider>();
        _mockClassifier = new Mock<IErrorClassifier>();
        _catalog = OperationalCatalog.Create();
        _mockRetryLogger = new Mock<ILogger<RetryPolicy>>();
        _mockFailureLogger = new Mock<ILogger<PersistenceFailureHandler>>();
        _mockDbLogger = new Mock<ILogger<DatabaseOperationLogger>>();

        var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
            .UseInMemoryDatabase($"triagetest-{Guid.NewGuid():N}")
            .Options;
        _dbContext = new TrueCommerceDbContext(options);

        // Add catalog partners to the database
        foreach (var partner in _catalog.Partners)
        {
            _dbContext.Partners.Add(new Domain.Entities.Partner
            {
                Id = partner.Id,
                PartnerCode = partner.PartnerCode,
                PartnerName = partner.PartnerName,
                PartnerTier = partner.PartnerTier,
                SourceSystem = partner.SourceSystem,
                IsActive = partner.IsActive,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
        }
        _dbContext.SaveChanges();

        SetupDefaultMocks();

        _retryPolicy = new RetryPolicy(_mockRetryLogger.Object);
        _failureHandler = new PersistenceFailureHandler(_mockFailureLogger.Object);
        _dbOperationLogger = new DatabaseOperationLogger(_mockDbLogger.Object);

        _auditLogService = new AuditLogService(_dbContext, Mock.Of<ILogger<AuditLogService>>());

        _service = new EventsTriageService(
            _mockProvider.Object,
            _dbContext,
            _retryPolicy,
            _failureHandler,
            _auditLogService);
    }

    private void SetupDefaultMocks()
    {
        _mockClassifier
            .Setup(c => c.Describe(It.IsAny<ErrorCategory>()))
            .Returns((ErrorCategory cat) => $"{cat} issue detected");

        _mockClassifier
            .Setup(c => c.GetRemediation(It.IsAny<ErrorCategory>()))
            .Returns("Check partner configuration and retry");

        _mockClassifier
            .Setup(c => c.GetFallbackReason(It.IsAny<ErrorCategory>()))
            .Returns("Classification unavailable, using fallback");
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }

    [Fact]
    public async Task TriageAsync_WithValidRequest_CallsProviderAsync()
    {
        var partner = _catalog.Partners[0];
        var request = new EventsTriageRequest
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-001",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "997Missing", ExternalReference = "PO-12345", RawPayload = "Missing ack" }
            }
        };

        var response = new EventsTriageResponse
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-001",
            Classification = "MissingAcknowledgement",
            Severity = 4,
            AiStatus = "Succeeded",
            Confidence = 0.93m,
            ProviderName = "DeterministicProvider",
            ModelName = "test-model",
            ModelVersion = "1.0",
            PromptVersion = "1.0"
        };

        _mockProvider
            .Setup(p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        var result = await _service.TriageAsync(request);

        result.Should().NotBeNull();
        result.Classification.Should().Be("MissingAcknowledgement");
        result.AiStatus.Should().Be("Succeeded");

        _mockProvider.Verify(
            p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TriageAsync_WithValidRequest_ReturnsResponseWithAllFields()
    {
        var partner = _catalog.Partners[0];
        var request = new EventsTriageRequest
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-002",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem> { new() { EventType = "Timeout", RawPayload = "Timeout" } }
        };

        var response = new EventsTriageResponse
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-002",
            Classification = "ConnectorTimeout",
            Severity = 3,
            AiStatus = "Succeeded",
            Confidence = 0.88m,
            Remediation = "Retry",
            ProviderName = "DeterministicProvider",
            ModelName = "test-model",
            ModelVersion = "1.0",
            PromptVersion = "1.0"
        };

        _mockProvider
            .Setup(p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        var result = await _service.TriageAsync(request);

        result.PartnerId.Should().NotBe(Guid.Empty);
        result.CorrelationId.Should().NotBeEmpty();
        result.Classification.Should().NotBeEmpty();
        result.AiStatus.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TriageAsync_WhenProviderReturnsSucceeded_SetsAiStatusCorrectly()
    {
        var partner = _catalog.Partners[0];
        var request = new EventsTriageRequest
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-003",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem> { new() { EventType = "Test", RawPayload = "Test" } }
        };

        var response = new EventsTriageResponse
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-003",
            Classification = "Unknown",
            AiStatus = "Succeeded",
            ProviderName = "DeterministicProvider",
            ModelName = "test-model",
            ModelVersion = "1.0",
            PromptVersion = "1.0"
        };

        _mockProvider
            .Setup(p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        var result = await _service.TriageAsync(request);

        result.AiStatus.Should().Be("Succeeded");
    }

    [Fact]
    public async Task TriageAsync_WithInvalidPartnerId_ThrowsInvalidOperationException()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "TEST-004",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem> { new() { EventType = "Test", RawPayload = "Test" } }
        };

        _mockProvider
            .Setup(p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EventsTriageResponse
            {
                Classification = "Unknown",
                AiStatus = "Succeeded",
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            });

        Func<Task> act = () => _service.TriageAsync(request);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task TriageAsync_CallsProviderWithCorrectRequest()
    {
        var partner = _catalog.Partners[0];
        var request = new EventsTriageRequest
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-005",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>()
        };

        _mockProvider
            .Setup(p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EventsTriageResponse
            {
                Classification = "Unknown",
                AiStatus = "Succeeded",
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            });

        await _service.TriageAsync(request);

        _mockProvider.Verify(
            p => p.TriageAsync(It.Is<EventsTriageRequest>(r => r.CorrelationId == "TEST-005"), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TriageAsync_WithValidRequest_PersistsTriagedEventToDatabase()
    {
        // Arrange
        var partner = _catalog.Partners[0];
        var request = new EventsTriageRequest
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-PERSIST-001",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "997Missing", ExternalReference = "PO-12345", RawPayload = "Missing ack" }
            }
        };

        var response = new EventsTriageResponse
        {
            PartnerId = partner.Id,
            CorrelationId = "TEST-PERSIST-001",
            Classification = "MissingAcknowledgement",
            Severity = 4,
            AiStatus = "Succeeded",
            Confidence = 0.93m,
            Remediation = "Check gateway",
            ModelName = "test-model",
            ModelVersion = "1.0",
            ProviderName = "DeterministicProvider",
            PromptVersion = "1.0"
        };

        _mockProvider
            .Setup(p => p.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

        // Act
        await _service.TriageAsync(request);

        // Assert - Verify that TriagedEvent was persisted to database
        var persisted = _dbContext.TriagedEvents
            .AsNoTracking()
            .FirstOrDefault(t => t.CorrelationId == "TEST-PERSIST-001");

        persisted.Should().NotBeNull();
        persisted!.ErrorCategory.Should().Be("MissingAcknowledgement");
        persisted.Severity.Should().Be(4);
        persisted.PartnerId.Should().Be(partner.Id);
    }
}
