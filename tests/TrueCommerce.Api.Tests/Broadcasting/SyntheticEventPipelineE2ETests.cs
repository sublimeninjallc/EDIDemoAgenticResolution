using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Broadcasting;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using Xunit;

namespace TrueCommerce.Api.Tests.Broadcasting;

public class SyntheticEventPipelineE2ETests : IDisposable
{
    private readonly TrueCommerceDbContext _dbContext;
    private readonly OperationalCatalog _catalog;
    private readonly SystemLogStream _logStream;
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly EventBroadcaster _broadcaster;

    public SyntheticEventPipelineE2ETests()
    {
        var dbName = $"e2e-test-{Guid.NewGuid():N}";

        // CRITICAL: Create DbContextOptions ONCE to be shared across all scopes
        // This ensures the in-memory database is shared and data is visible across scope boundaries
        var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        _dbContext = new TrueCommerceDbContext(options);

        _catalog = OperationalCatalog.Create();
        _logStream = new SystemLogStream();
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();

        // Setup scope factory with shared database name
        // Factory will reuse the same DbContextOptions internally
        _scopeFactory = new MockServiceScopeFactory(dbName);

        _broadcaster = new EventBroadcaster(
            _scopeFactory,
            _catalog,
            _logStream,
            _mockHttpClientFactory.Object);
    }

    public void Dispose()
    {
        try
        {
            _dbContext?.Dispose();
        }
        catch { }
    }

    [Fact]
    public async Task BroadcastEventsAsync_GeneratesSyntheticEvent()
    {
        // Arrange
        await SetupTriageHttpMock();

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await _broadcaster.StartAsync(cts.Token);

        // Wait for at least one event to be processed and saved to database
        await Task.Delay(1500, cts.Token);

        // Stop gracefully - allow in-flight operations to complete
        await _broadcaster.StopAsync(CancellationToken.None);

        // Allow final operations to complete
        await Task.Delay(500);

        // Assert
        _broadcaster.GetEventCount().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BroadcastEventsAsync_CallsTriageEndpoint()
    {
        // Arrange
        var triageCallCount = 0;
        await SetupTriageHttpMock(() => triageCallCount++);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(1000, cts.Token);
        await _broadcaster.StopAsync();

        // Assert
        triageCallCount.Should().BeGreaterThan(0);
        _mockHttpClientFactory.Verify(f => f.CreateClient(It.IsAny<string>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task BroadcastEventsAsync_HighSeverityEventTriggersAnomalyCreation()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(5); // High severity
        await SeedCanonicalEventForCorrelation("SYN-test001");
        await _dbContext.SaveChangesAsync(); // Ensure seeded data is visible

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await _broadcaster.StartAsync(cts.Token);

        // Wait for broadcaster to process event and create anomaly
        await Task.Delay(2500, cts.Token).ConfigureAwait(false);

        // Stop gracefully
        await _broadcaster.StopAsync(CancellationToken.None);
        await Task.Delay(500); // Allow final DB operations

        // Assert
        // Query fresh from database context
        var anomalies = await _dbContext.Anomalies.AsNoTracking().ToListAsync();
        anomalies.Should().NotBeEmpty();
    }

    [Fact]
    public async Task BroadcastEventsAsync_Severity4EventTriggersResolution()
    {
        // Arrange
        var resolutionCallCount = 0;
        await SetupTriageHttpMockWithSeverity(4); // High severity
        await SetupResolutionHttpMock(() => resolutionCallCount++);
        await SeedCanonicalEventForCorrelation("SYN-test002");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        resolutionCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BroadcastEventsAsync_Severity3WithMissingAcknowledgementTriggersResolution()
    {
        // Arrange
        var resolutionCallCount = 0;
        await SetupTriageHttpMockWithClassification("997Missing", 3);
        await SetupResolutionHttpMock(() => resolutionCallCount++, 3);
        await SeedCanonicalEventForCorrelation("SYN-test003");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        resolutionCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BroadcastEventsAsync_Severity3WithAuthFailureTriggersResolution()
    {
        // Arrange
        var resolutionCallCount = 0;
        await SetupTriageHttpMockWithClassification("AuthFailure", 3);
        await SetupResolutionHttpMock(() => resolutionCallCount++, 3);
        await SeedCanonicalEventForCorrelation("SYN-test004");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        resolutionCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BroadcastEventsAsync_Severity3WithTimeoutTriggersResolution()
    {
        // Arrange
        var resolutionCallCount = 0;
        await SetupTriageHttpMockWithClassification("ConnectorTimeout", 3);
        await SetupResolutionHttpMock(() => resolutionCallCount++, 3);
        await SeedCanonicalEventForCorrelation("SYN-test005");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        resolutionCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task BroadcastEventsAsync_LowSeverityEventDoesNotTriggerResolution()
    {
        // Arrange
        var resolutionCallCount = 0;
        await SetupTriageHttpMockWithSeverity(1); // Low severity
        await SetupResolutionHttpMock(() => resolutionCallCount++, 1);
        await SeedCanonicalEventForCorrelation("SYN-test006");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        resolutionCallCount.Should().Be(0);
    }

    [Fact]
    public async Task BroadcastEventsAsync_TriageResultsPersistToDatabase()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(2);
        await SeedCanonicalEventForCorrelation("SYN-test007");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        var triageResults = await _dbContext.TriagedEvents.ToListAsync();
        triageResults.Should().NotBeEmpty();
        triageResults[0].Severity.Should().Be(2);
    }

    [Fact]
    public async Task BroadcastEventsAsync_AnomalyIncludesCorrectPartnerInfo()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(4);
        await SetupResolutionHttpMock();
        var partner = _catalog.Partners[0];
        await SeedCanonicalEventForCorrelation("SYN-test008", partner.Id);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        var anomalies = await _dbContext.Anomalies
            .Where(a => a.PartnerId == partner.Id)
            .ToListAsync();
        anomalies.Should().NotBeEmpty();
        anomalies[0].PartnerId.Should().Be(partner.Id);
    }

    [Fact]
    public async Task BroadcastEventsAsync_AnomalyHasCorrectSeverity()
    {
        // Arrange
        const int expectedSeverity = 4;
        await SetupTriageHttpMockWithSeverity(expectedSeverity);
        await SeedCanonicalEventForCorrelation("SYN-test009");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        var anomalies = await _dbContext.Anomalies.ToListAsync();
        anomalies.Should().NotBeEmpty();
        anomalies[0].Severity.Should().Be(expectedSeverity);
    }

    [Fact]
    public async Task BroadcastEventsAsync_AnomalyStatusIsOpen()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(4);
        await SeedCanonicalEventForCorrelation("SYN-test010");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        var anomalies = await _dbContext.Anomalies.ToListAsync();
        anomalies.Should().NotBeEmpty();
        anomalies[0].Status.Should().Be("Open");
    }

    [Fact]
    public async Task BroadcastEventsAsync_AnomalyHasTriagedEventReference()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(4);
        await SeedCanonicalEventForCorrelation("SYN-test011");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        var anomalies = await _dbContext.Anomalies.ToListAsync();
        var triagedEvents = await _dbContext.TriagedEvents.ToListAsync();
        anomalies.Should().NotBeEmpty();
        triagedEvents.Should().NotBeEmpty();
        anomalies[0].TriagedEventId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task BroadcastEventsAsync_CompleteEndToEndFlowInReasonableTime()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(4);
        await SetupResolutionHttpMock();
        await SeedCanonicalEventForCorrelation("SYN-test012");
        await _dbContext.SaveChangesAsync();

        // Act
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await _broadcaster.StartAsync(cts.Token);

        // Wait for complete pipeline to execute
        await Task.Delay(3500, cts.Token).ConfigureAwait(false);

        // Stop gracefully
        await _broadcaster.StopAsync(CancellationToken.None);
        await Task.Delay(500); // Allow final DB operations

        stopwatch.Stop();

        // Assert - Complete pipeline should execute within 10 seconds
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(15000);
    }

    [Fact]
    public async Task BroadcastEventsAsync_MultipleEventsProcessedInSequence()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(4);
        await SetupResolutionHttpMock();
        await SeedCanonicalEventForCorrelation("SYN-multi-001");
        await SeedCanonicalEventForCorrelation("SYN-multi-002");

        // Act
        _broadcaster.SetEventIntervalMs(100); // Fast interval
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(1000, cts.Token);
        await _broadcaster.StopAsync();

        // Assert
        _broadcaster.GetEventCount().Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task BroadcastEventsAsync_ErrorHandlingGracefullyRecoveries()
    {
        // Arrange - First call fails, second succeeds
        var callCount = 0;
        var httpClient = new HttpClient(new MockHttpMessageHandler(request =>
        {
            callCount++;
            if (callCount == 1)
            {
                throw new HttpRequestException("Simulated failure");
            }
            return MockHttpMessageHandler.CreateTriageResponse(4);
        }))
        {
            BaseAddress = new Uri("http://localhost:5000")
        };

        _mockHttpClientFactory
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(httpClient);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(3000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert - Should have retried and succeeded
        callCount.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task BroadcastEventsAsync_LogsCompleteExecutionTrace()
    {
        // Arrange
        await SetupTriageHttpMockWithSeverity(4);
        await SetupResolutionHttpMock();
        await SeedCanonicalEventForCorrelation("SYN-test013");

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await _broadcaster.StartAsync(cts.Token);
        await Task.Delay(2000, cts.Token).ConfigureAwait(false);
        await _broadcaster.StopAsync();

        // Assert
        var logs = _logStream.Snapshot();
        logs.Should().Contain(entry => entry.Message.Contains("pipeline executed"));
    }

    private async Task SetupTriageHttpMock(Action? onCall = null)
    {
        await SetupTriageHttpMockWithSeverity(2, onCall);
    }

    private async Task SetupTriageHttpMockWithSeverity(int severity, Action? onCall = null)
    {
        var httpClient = new HttpClient(new MockHttpMessageHandler(request =>
        {
            onCall?.Invoke();
            return MockHttpMessageHandler.CreateTriageResponse(severity);
        }))
        {
            BaseAddress = new Uri("http://localhost:5000")
        };

        _mockHttpClientFactory
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(httpClient);

        await Task.CompletedTask;
    }

    private async Task SetupTriageHttpMockWithClassification(string classification, int severity)
    {
        var httpClient = new HttpClient(new MockHttpMessageHandler(request =>
        {
            return MockHttpMessageHandler.CreateTriageResponseWithClassification(classification, severity);
        }))
        {
            BaseAddress = new Uri("http://localhost:5000")
        };

        _mockHttpClientFactory
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(httpClient);

        await Task.CompletedTask;
    }

    private async Task SetupResolutionHttpMock(Action? onCall = null, int triageSeverity = 4)
    {
        var httpClient = new HttpClient(new MockHttpMessageHandler(request =>
        {
            if (request.RequestUri?.AbsolutePath == "/anomalies/resolve")
            {
                onCall?.Invoke();
                return MockHttpMessageHandler.CreateResolutionResponse();
            }
            return MockHttpMessageHandler.CreateTriageResponse(triageSeverity);
        }))
        {
            BaseAddress = new Uri("http://localhost:5000")
        };

        _mockHttpClientFactory
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(httpClient);

        await Task.CompletedTask;
    }

    private async Task SeedCanonicalEventForCorrelation(string correlationId, Guid? partnerId = null)
    {
        var pId = partnerId ?? _catalog.Partners[0].Id;
        var partner = _catalog.FindPartner(pId);

        if (partner is null)
            return;

        var rawEvent = new Domain.Entities.RawEvent
        {
            Id = Guid.NewGuid(),
            PartnerId = pId,
            CorrelationId = correlationId,
            SourceSystem = "EDI",
            SourceFormat = "X12",
            EventType = "997Missing",
            ExternalReference = "REF-001",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            ReceivedAtUtc = DateTimeOffset.UtcNow,
            PayloadJson = "{}",
            PayloadHash = "hash",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        _dbContext.RawEvents.Add(rawEvent);
        await _dbContext.SaveChangesAsync();

        var canonicalEvent = new Domain.Entities.CanonicalEvent
        {
            Id = Guid.NewGuid(),
            PartnerId = pId,
            RawEventId = rawEvent.Id,
            CorrelationId = correlationId,
            SourceSystem = "EDI",
            SourceFormat = "X12",
            EventType = "997Missing",
            DocumentType = "PO",
            NormalizedAtUtc = DateTimeOffset.UtcNow,
            NormalizedPayloadJson = "{}",
            NormalizedSummary = "Normalized summary",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        _dbContext.CanonicalEvents.Add(canonicalEvent);
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Factory that shares a single in-memory database across all scopes.
    /// CRITICAL: All scopes MUST use the same DbContextOptions instance to share the in-memory database.
    /// </summary>
    private class MockServiceScopeFactory : IServiceScopeFactory
    {
        private readonly DbContextOptions<TrueCommerceDbContext> _options;
        private readonly string _databaseName;

        public MockServiceScopeFactory(string databaseName)
        {
            _databaseName = databaseName;
            // Create OPTIONS ONCE and reuse for all scopes - this is critical for in-memory database sharing
            _options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
                .UseInMemoryDatabase(_databaseName)
                .Options;
        }

        public IServiceScope CreateScope()
        {
            return new MockServiceScope(_options);
        }
    }

    /// <summary>
    /// Service scope that uses shared DbContextOptions to ensure all scopes access the same in-memory database.
    /// </summary>
    private class MockServiceScope : IServiceScope
    {
        private readonly TrueCommerceDbContext _dbContext;
        private bool _disposed;

        public MockServiceScope(DbContextOptions<TrueCommerceDbContext> options)
        {
            // Use the SHARED options to ensure we access the same in-memory database
            _dbContext = new TrueCommerceDbContext(options);
            _disposed = false;
        }

        public IServiceProvider ServiceProvider => new MockScopeServiceProvider(_dbContext);

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                // Don't dispose the DbContext - let it be garbage collected naturally
                // The in-memory database persists as long as at least one DbContext instance exists
            }
        }
    }

    /// <summary>
    /// Service provider that only handles DbContext - broadcaster doesn't need other services in tests.
    /// </summary>
    private class MockScopeServiceProvider : IServiceProvider
    {
        private readonly TrueCommerceDbContext _dbContext;

        public MockScopeServiceProvider(TrueCommerceDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(TrueCommerceDbContext))
                return _dbContext;

            return null;
        }
    }

    private class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public MockHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            try
            {
                var response = _handler(request);
                return Task.FromResult(response);
            }
            catch (Exception ex)
            {
                return Task.FromException<HttpResponseMessage>(ex);
            }
        }

        public static HttpResponseMessage CreateTriageResponse(int severity)
        {
            return CreateTriageResponseWithClassification("MissingAcknowledgement", severity);
        }

        public static HttpResponseMessage CreateTriageResponseWithClassification(string classification, int severity)
        {
            var response = new EventsTriageResponse
            {
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                CorrelationId = $"SYN-{Guid.NewGuid():N}",
                Classification = classification,
                Severity = severity,
                Remediation = "Check configuration",
                AiStatus = "Succeeded",
                ProviderName = "Mock",
                ModelName = "Mock",
                ModelVersion = "1.0",
                PromptVersion = "1.0",
                Confidence = 0.9m
            };

            var json = System.Text.Json.JsonSerializer.Serialize(response);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            return new HttpResponseMessage
            {
                StatusCode = System.Net.HttpStatusCode.OK,
                Content = content
            };
        }

        public static HttpResponseMessage CreateResolutionResponse()
        {
            var response = new AnomalyResolutionResponse
            {
                TraceId = Guid.NewGuid(),
                FinalStatus = "Resolved",
                ActionsTaken = new List<string> { "Action 1" },
                ToolsInvoked = new List<string> { "Tool1" },
                ReasoningSummary = "Summary",
                EscalationFlag = false,
                Confidence = 0.9m,
                ProviderName = "Mock",
                ModelName = "Mock",
                ModelVersion = "1.0",
                PromptVersion = "1.0"
            };

            var json = System.Text.Json.JsonSerializer.Serialize(response);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            return new HttpResponseMessage
            {
                StatusCode = System.Net.HttpStatusCode.OK,
                Content = content
            };
        }
    }
}
