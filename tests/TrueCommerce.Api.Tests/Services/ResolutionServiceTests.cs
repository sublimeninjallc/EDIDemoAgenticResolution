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
using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Application.Tools;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Resilience;
using Xunit;

namespace TrueCommerce.Api.Tests.Services;

public class ResolutionServiceTests : IDisposable
{
    private readonly Mock<IResolutionAgentProvider> _mockProvider;
    private readonly Mock<IOperationalToolRegistry> _mockToolRegistry;
    private readonly OperationalCatalog _catalog;
    private readonly AnomalyResolutionService _service;
    private readonly TrueCommerceDbContext _dbContext;
    private readonly Mock<ILogger<RetryPolicy>> _mockRetryLogger;
    private readonly Mock<ILogger<PersistenceFailureHandler>> _mockFailureLogger;
    private readonly Mock<ILogger<DatabaseOperationLogger>> _mockDbLogger;
    private readonly RetryPolicy _retryPolicy;
    private readonly PersistenceFailureHandler _failureHandler;
    private readonly DatabaseOperationLogger _dbOperationLogger;
    private readonly AuditLogService _auditLogService;

    public ResolutionServiceTests()
    {
        _mockProvider = new Mock<IResolutionAgentProvider>();
        _mockToolRegistry = new Mock<IOperationalToolRegistry>();
        _catalog = OperationalCatalog.Create();
        _mockRetryLogger = new Mock<ILogger<RetryPolicy>>();
        _mockFailureLogger = new Mock<ILogger<PersistenceFailureHandler>>();
        _mockDbLogger = new Mock<ILogger<DatabaseOperationLogger>>();

        var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
            .UseInMemoryDatabase($"resolutiontest-{Guid.NewGuid():N}")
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

        // Create test anomalies
        var anomaly1 = new Domain.Entities.Anomaly
        {
            Id = Guid.Parse("550e8400-e29b-41d4-a716-446655440001"),
            PartnerId = _catalog.Partners[0].Id,
            Title = "Test Anomaly 1",
            Status = "Open",
            Severity = 5,
            DetectedAtUtc = DateTimeOffset.UtcNow,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        var anomaly2 = new Domain.Entities.Anomaly
        {
            Id = Guid.Parse("550e8400-e29b-41d4-a716-446655440002"),
            PartnerId = _catalog.Partners[1].Id,
            Title = "Test Anomaly 2",
            Status = "Open",
            Severity = 3,
            DetectedAtUtc = DateTimeOffset.UtcNow,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        _dbContext.Anomalies.Add(anomaly1);
        _dbContext.Anomalies.Add(anomaly2);
        _dbContext.SaveChanges();

        SetupDefaultMocks();

        _retryPolicy = new RetryPolicy(_mockRetryLogger.Object);
        _failureHandler = new PersistenceFailureHandler(_mockFailureLogger.Object);
        _dbOperationLogger = new DatabaseOperationLogger(_mockDbLogger.Object);

        _auditLogService = new AuditLogService(_dbContext, Mock.Of<ILogger<AuditLogService>>());

        _service = new AnomalyResolutionService(
            _mockProvider.Object,
            _mockToolRegistry.Object,
            _dbContext,
            _retryPolicy,
            _failureHandler,
            _auditLogService);
    }

    private void SetupDefaultMocks()
    {
        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
                new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    Summary = $"{toolName} executed successfully",
                    CompletedAtUtc = DateTimeOffset.UtcNow
                });
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }

    [Fact]
    public async Task ResolveAsync_WithValidRequest_CallsProvider()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse
            {
                Classification = "MissingAcknowledgement",
                Severity = 4
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier1",
                DocumentType = "X12",
                ExpectedCadence = "Daily"
            }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Resolved,
            Escalate = false,
            Confidence = 0.85m,
            Summary = "Resolved",
            ToolNames = new List<string> { "check_partner_health" },
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperationalToolResult
            {
                Status = ToolStatus.Succeeded,
                ToolName = "check_partner_health",
                Summary = "Health check passed",
                CompletedAtUtc = DateTimeOffset.UtcNow
            });

        var result = await _service.ResolveAsync(request);

        result.Should().NotBeNull();
        result.FinalStatus.Should().Be("Resolved");
        _mockProvider.Verify(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ResolveAsync_PassesAlertContextMetadataToPlanner()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "DelayedSync", Severity = 5 },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier1",
                DocumentType = "X12",
                ExpectedCadence = "Daily",
                HistoricalSyncPatterns = "Daily syncs; last success 26h ago",
                LastKnownStatus = "Degraded"
            }
        };

        OperationalToolContext? capturedContext = null;
        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Callback<OperationalToolContext, CancellationToken>((ctx, _) => capturedContext = ctx)
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                ToolNames = new List<string>(),
                ProviderMetadata = new ProviderMetadata()
            });

        await _service.ResolveAsync(request);

        capturedContext.Should().NotBeNull();
        capturedContext!.HistoricalSyncPatterns.Should().Be("Daily syncs; last success 26h ago");
        capturedContext.LastKnownStatus.Should().Be("Degraded");
    }

    [Fact]
    public async Task ResolveAsync_DerivesAlertContextFromPartnerWhenOmitted()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "DelayedSync", Severity = 5 },
            BusinessContext = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" }
        };

        OperationalToolContext? capturedContext = null;
        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Callback<OperationalToolContext, CancellationToken>((ctx, _) => capturedContext = ctx)
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                ToolNames = new List<string>(),
                ProviderMetadata = new ProviderMetadata()
            });

        await _service.ResolveAsync(request);

        capturedContext.Should().NotBeNull();
        capturedContext!.HistoricalSyncPatterns.Should().NotBeNullOrWhiteSpace();
        capturedContext.LastKnownStatus.Should().Be("Active");
    }

    [Fact]
    public async Task ResolveAsync_PersistsPromptVersionOnResolutionTrace()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "MissingAcknowledgement", Severity = 4 },
            BusinessContext = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Resolved,
            ToolNames = new List<string> { "check_partner_health" },
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "TestProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "2.3"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        var result = await _service.ResolveAsync(request);

        var trace = _dbContext.ResolutionTraces.First(t => t.Id == result.TraceId);
        trace.PromptVersion.Should().Be("2.3");
        result.PromptVersion.Should().Be("2.3");
    }

    [Fact]
    public async Task ResolveAsync_WithEscalation_SetsEscalationFlag()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "UpstreamOutage", Severity = 9 },
            BusinessContext = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Escalated,
            Escalate = true,
            ToolNames = new List<string>(),
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        var result = await _service.ResolveAsync(request);

        result.EscalationFlag.Should().BeTrue();
        result.FinalStatus.Should().Be("Escalated");
    }

    [Fact]
    public async Task ResolveAsync_WithMultipleTools_ExecutesAllTools()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var toolNames = new List<string> { "check_partner_health", "check_sync_history", "notify_partner_outreach" };
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "ConnectorTimeout", Severity = 5 },
            BusinessContext = new BusinessContext { PartnerTier = "Tier1", DocumentType = "JSON", ExpectedCadence = "Hourly" }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Resolved,
            ToolNames = toolNames,
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        var result = await _service.ResolveAsync(request);

        result.ToolsInvoked.Should().HaveCount(3);
        result.ToolsInvoked.Should().Contain("check_partner_health");
        result.ToolsInvoked.Should().Contain("check_sync_history");
        result.ToolsInvoked.Should().Contain("notify_partner_outreach");

        foreach (var toolName in toolNames)
        {
            _mockToolRegistry.Verify(
                r => r.ExecuteAsync(toolName, It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }

    [Fact]
    public async Task ResolveAsync_WhenToolFails_ContinuesWithOtherTools()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var toolNames = new List<string> { "check_partner_health", "escalate_to_operations" };
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "AuthenticationFailure", Severity = 7 },
            BusinessContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Escalated,
            Escalate = true,
            ToolNames = toolNames,
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        var callCount = 0;
        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                callCount++;
                return new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = callCount == 1 ? ToolStatus.Failed : ToolStatus.Succeeded,
                    Summary = callCount == 1 ? "Health check failed" : "Escalation succeeded",
                    CompletedAtUtc = DateTimeOffset.UtcNow
                };
            });

        var result = await _service.ResolveAsync(request);

        result.ToolsInvoked.Should().HaveCount(2);
        result.FinalStatus.Should().Be("Escalated");

        _mockToolRegistry.Verify(
            r => r.ExecuteAsync("check_partner_health", It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()),
            Times.Once);
        _mockToolRegistry.Verify(
            r => r.ExecuteAsync("escalate_to_operations", It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ResolveAsync_WithInvalidAnomalyId_AutoCreatesAnomaly()
    {
        // The service will auto-create an anomaly if it doesn't exist
        var validPartnerId = _catalog.Partners[0].Id;
        var newAnomalyId = Guid.NewGuid();

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = newAnomalyId,
            PartnerId = validPartnerId,
            TriageResult = new EventsTriageResponse
            {
                Classification = "Unknown",
                Severity = 3
            },
            BusinessContext = new BusinessContext()
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Resolved,
            ToolNames = new List<string>(),
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        var result = await _service.ResolveAsync(request);

        result.Should().NotBeNull();
        result.FinalStatus.Should().Be("Resolved");
    }

    [Fact]
    public async Task ResolveAsync_WithInvalidPartnerId_ThrowsInvalidOperationException()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = _dbContext.Anomalies.First().Id,
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse
            {
                Classification = "Unknown",
                Severity = 3
            },
            BusinessContext = new BusinessContext()
        };

        Func<Task> act = () => _service.ResolveAsync(request);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ResolveAsync_ResponseContainsRequiredFields()
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse { Classification = "MissingAcknowledgement", Severity = 4 },
            BusinessContext = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Resolved,
            Confidence = 0.85m,
            Summary = "Resolved successfully",
            ToolNames = new List<string> { "check_partner_health" },
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperationalToolResult
            {
                Status = ToolStatus.Succeeded,
                ToolName = "check_partner_health",
                Summary = "Health check passed",
                CompletedAtUtc = DateTimeOffset.UtcNow
            });

        var result = await _service.ResolveAsync(request);

        result.TraceId.Should().NotBe(Guid.Empty);
        result.FinalStatus.Should().NotBeNullOrEmpty();
        result.Confidence.Should().BeGreaterThan(0);
        result.ReasoningSummary.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("Resolved")]
    [InlineData("Escalated")]
    [InlineData("Deferred")]
    [InlineData("Blocked")]
    public async Task ResolveAsync_FinalStatusMustBeValid(string validStatus)
    {
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse
            {
                Classification = "Unknown",
                Severity = 3
            },
            BusinessContext = new BusinessContext()
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = Enum.Parse<ResolutionStatus>(validStatus),
            ToolNames = new List<string>(),
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        var result = await _service.ResolveAsync(request);

        result.FinalStatus.Should().BeOneOf("Resolved", "Escalated", "Deferred", "Blocked");
    }

    [Fact]
    public async Task ResolveAsync_WithValidRequest_PersistsResolutionTraceToDatabase()
    {
        // Arrange
        var anomaly = _dbContext.Anomalies.First();
        var partner = _catalog.Partners[0];

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            TriageResult = new EventsTriageResponse
            {
                Classification = "MissingAcknowledgement",
                Severity = 4
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier1",
                DocumentType = "X12",
                ExpectedCadence = "Daily"
            }
        };

        var plan = new ResolutionPlan
        {
            FinalStatus = ResolutionStatus.Resolved,
            Escalate = false,
            Confidence = 0.85m,
            Summary = "Resolved",
            ToolNames = new List<string> { "check_partner_health" },
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicProvider",
                ModelName = "test-model",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            }
        };

        _mockProvider
            .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(plan);

        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperationalToolResult
            {
                Status = ToolStatus.Succeeded,
                ToolName = "check_partner_health",
                Summary = "Health check passed",
                CompletedAtUtc = DateTimeOffset.UtcNow
            });

        // Act
        var result = await _service.ResolveAsync(request);

        // Assert - Verify that ResolutionTrace was persisted to database
        var persistedTrace = _dbContext.ResolutionTraces
            .AsNoTracking()
            .FirstOrDefault(r => r.Id == result.TraceId);

        persistedTrace.Should().NotBeNull();
        persistedTrace!.AnomalyId.Should().Be(anomaly.Id);
        persistedTrace.PartnerId.Should().Be(partner.Id);
        persistedTrace.ResolutionState.Should().Be("Resolved");

        // Verify that ToolCallRecords were persisted
        var toolCalls = _dbContext.ToolCallRecords
            .AsNoTracking()
            .Where(t => t.ResolutionTraceId == result.TraceId)
            .ToList();

        toolCalls.Should().HaveCount(1);
        toolCalls.First().ToolName.Should().Be("check_partner_health");
    }
}
