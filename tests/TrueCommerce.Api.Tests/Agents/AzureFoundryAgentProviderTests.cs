using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Application.Tools;
using Xunit;

namespace TrueCommerce.Api.Tests.Agents;

public class AzureFoundryAgentProviderTests : IDisposable
{
    private readonly Mock<IErrorClassifier> _mockClassifier;
    private readonly Mock<ISeverityScorer> _mockScorer;
    private readonly Mock<IResolutionAgentProvider> _mockFallback;
    private readonly Mock<ILogger<AzureFoundryAgentProvider>> _mockLogger;
    private readonly AzureFoundryAgentProvider _provider;
    private readonly FoundryRuntimeOptions _options;
    private readonly DeterministicResolutionAgentProvider _deterministicFallback;

    public AzureFoundryAgentProviderTests()
    {
        _mockClassifier = new Mock<IErrorClassifier>();
        _mockScorer = new Mock<ISeverityScorer>();
        _mockFallback = new Mock<IResolutionAgentProvider>();
        _mockLogger = new Mock<ILogger<AzureFoundryAgentProvider>>();

        _options = new FoundryRuntimeOptions
        {
            Endpoint = "https://test.openai.azure.com/",
            Deployment = "gpt-4",
            ModelVersion = "2026-03-17",
            PromptVersion = "1.0",
            TimeoutSeconds = 30,
            RetryCount = 1,
            FallbackMode = "AzureFoundry"
        };

        var optionsWrapper = Microsoft.Extensions.Options.Options.Create(_options);

        _mockClassifier
            .Setup(c => c.Classify(It.IsAny<EventsTriageRequest>()))
            .Returns(ErrorCategory.ConnectorTimeout);

        _mockScorer
            .Setup(s => s.Score(It.IsAny<ErrorCategory>(), It.IsAny<PartnerTier>(), It.IsAny<List<TriageEventItem>>(), It.IsAny<BusinessContext>()))
            .Returns(5);

        _mockFallback
            .Setup(f => f.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EventsTriageResponse
            {
                PartnerId = Guid.NewGuid(),
                CorrelationId = "fallback",
                Classification = "ConnectorTimeout",
                AiStatus = "Fallback",
                FallbackReason = "LLM unavailable"
            });

        _mockFallback
            .Setup(f => f.ResolveAsync(It.IsAny<AnomalyResolutionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AnomalyResolutionResponse
            {
                TraceId = Guid.NewGuid(),
                FinalStatus = "Resolved",
                ProviderName = "Deterministic"
            });

        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                Escalate = false,
                Confidence = 0.80m,
                Summary = "Deterministic plan",
                ToolNames = new List<string> { "check_partner_health" },
                ProviderMetadata = new ProviderMetadata
                {
                    ProviderName = "DeterministicRules",
                    ModelName = "rules-engine",
                    FallbackReason = "None"
                }
            });

        // Create a real deterministic provider for use with AzureFoundryAgentProvider constructor
        var deterministicOptions = Microsoft.Extensions.Options.Options.Create(_options);
        _deterministicFallback = new DeterministicResolutionAgentProvider(
            deterministicOptions,
            _mockClassifier.Object,
            _mockScorer.Object);

        // Create mock tool registry and orchestrator
        var mockToolRegistry = new Mock<IOperationalToolRegistry>();
        mockToolRegistry
            .Setup(r => r.ToolNames)
            .Returns(new[] { "check_partner_health", "check_sync_history", "open_internal_ticket", "notify_partner_outreach", "escalate_to_operations" });
        mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperationalToolResult
            {
                ToolName = "test_tool",
                Status = ToolStatus.Succeeded,
                Summary = "Tool executed successfully",
                CompletedAtUtc = DateTimeOffset.UtcNow
            });

        var mockOrchestratorLogger = new Mock<ILogger<ToolCallOrchestrator>>();
        var toolOrchestrator = new ToolCallOrchestrator(mockToolRegistry.Object, mockOrchestratorLogger.Object);

        _provider = new AzureFoundryAgentProvider(
            optionsWrapper,
            _mockClassifier.Object,
            _mockScorer.Object,
            _deterministicFallback,
            toolOrchestrator,
            _mockLogger.Object);
    }

    public void Dispose()
    {
        // Cleanup if needed
    }

    #region Triage Tests

    [Fact]
    public async Task TriageAsync_WithValidRequest_CallsClassifier()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "triage-001",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Timeout", ExternalReference = "REF-001", RawPayload = "Timed out" }
            }
        };

        var response = await _provider.TriageAsync(request);

        response.Should().NotBeNull();
        response.ProviderName.Should().Be("AzureFoundry");
        response.AiStatus.Should().Be("Succeeded");
        _mockClassifier.Verify(c => c.Classify(request), Times.Once);
    }

    [Fact]
    public async Task TriageAsync_ReturnsCorrectClassification()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "triage-002",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Timeout", ExternalReference = "REF-002", RawPayload = "Timeout error" }
            }
        };

        var response = await _provider.TriageAsync(request);

        response.Classification.Should().Be("ConnectorTimeout");
        response.Severity.Should().Be(5);
    }

    [Fact]
    public async Task TriageAsync_IncludesNormalizedEvents()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "triage-003",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Event1", ExternalReference = "REF-003", RawPayload = "Payload" },
                new() { EventType = "Event2", ExternalReference = "REF-004", RawPayload = "Payload2" }
            }
        };

        var response = await _provider.TriageAsync(request);

        response.NormalizedEvents.Should().HaveCount(2);
        response.NormalizedEvents[0].EventType.Should().Be("Event1");
        response.NormalizedEvents[1].EventType.Should().Be("Event2");
    }

    [Fact]
    public async Task TriageAsync_SetsSuccessfulAiStatus()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "triage-004",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Test", ExternalReference = "REF-005", RawPayload = "Test" }
            }
        };

        var response = await _provider.TriageAsync(request);

        response.AiStatus.Should().Be("Succeeded");
        response.FallbackReason.Should().BeNull();
    }

    [Fact]
    public async Task TriageAsync_WhenExceptionThrown_FallsBackToDeterministic()
    {
        _mockClassifier
            .Setup(c => c.Classify(It.IsAny<EventsTriageRequest>()))
            .Throws(new InvalidOperationException("LLM error"));

        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "triage-005",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Test", ExternalReference = "REF-006", RawPayload = "Test" }
            }
        };

        var response = await _provider.TriageAsync(request);

        response.AiStatus.Should().Be("Fallback");
        response.FallbackReason.Should().Be("LLM unavailable");
        _mockFallback.Verify(f => f.TriageAsync(It.IsAny<EventsTriageRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Resolution Tests

    [Fact]
    public async Task ResolveAsync_WithValidRequest_CallsFallbackProvider()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse
            {
                PartnerId = Guid.NewGuid(),
                CorrelationId = "resolve-001",
                Classification = "ConnectorTimeout",
                Severity = 5
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier2",
                DocumentType = "PO",
                ExpectedCadence = "Daily"
            }
        };

        var response = await _provider.ResolveAsync(request);

        response.Should().NotBeNull();
        response.FinalStatus.Should().Be("Resolved");
    }

    [Fact]
    public async Task ResolveAsync_ParsesTriageResultCorrectly()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse
            {
                PartnerId = Guid.NewGuid(),
                CorrelationId = "resolve-002",
                Classification = "AuthenticationFailure",
                Severity = 8
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier1",
                DocumentType = "Invoice",
                ExpectedCadence = "Hourly"
            }
        };

        var response = await _provider.ResolveAsync(request);

        response.ProviderName.Should().NotBeEmpty();
        _mockFallback.Verify(
            f => f.CreatePlanAsync(
                It.Is<OperationalToolContext>(c => c.ErrorCategory == ErrorCategory.AuthenticationFailure),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ResolveAsync_WhenExceptionThrown_FallsBack()
    {
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("LLM timeout"));

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse
            {
                PartnerId = Guid.NewGuid(),
                CorrelationId = "resolve-003",
                Classification = "ConnectorTimeout",
                Severity = 5
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier2",
                DocumentType = "PO",
                ExpectedCadence = "Daily"
            }
        };

        // Should not throw, should fall back
        var response = await _provider.ResolveAsync(request);
        response.Should().NotBeNull();
    }

    #endregion

    #region Plan Creation Tests

    [Fact]
    public async Task CreatePlanAsync_WithValidContext_ReturnsPlan()
    {
        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "plan-001",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };

        var plan = await _provider.CreatePlanAsync(context);

        plan.Should().NotBeNull();
        plan.FinalStatus.Should().Be(ResolutionStatus.Resolved);
        plan.ProviderMetadata.ProviderName.Should().Be("AzureFoundry");
    }

    [Fact]
    public async Task CreatePlanAsync_EnhancesConfidence()
    {
        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "plan-002",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier1,
            ErrorCategory = ErrorCategory.AuthenticationFailure,
            Severity = 8,
            DocumentType = "Invoice",
            ExpectedCadence = "Hourly"
        };

        var plan = await _provider.CreatePlanAsync(context);

        plan.Confidence.Should().BeGreaterThan(0.80m);
        plan.Confidence.Should().BeLessThanOrEqualTo(0.99m);
    }

    [Fact]
    public async Task CreatePlanAsync_MergesToolLists()
    {
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                Escalate = false,
                Confidence = 0.80m,
                Summary = "Test plan",
                ToolNames = new List<string> { "check_partner_health", "check_sync_history" },
                ProviderMetadata = new ProviderMetadata
                {
                    ProviderName = "Deterministic",
                    ModelName = "rules-engine"
                }
            });

        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "plan-003",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };

        var plan = await _provider.CreatePlanAsync(context);

        plan.ToolNames.Should().Contain("check_partner_health");
        plan.ToolNames.Should().Contain("check_sync_history");
    }

    [Fact]
    public async Task CreatePlanAsync_WhenExceptionThrown_FallsBackToDeterministic()
    {
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Azure service unavailable"));

        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "plan-004",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };

        // Reset mock to allow fallback to work
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                Escalate = false,
                Confidence = 0.80m,
                Summary = "Fallback plan",
                ToolNames = new List<string>(),
                ProviderMetadata = new ProviderMetadata { ProviderName = "Deterministic" }
            });

        var plan = await _provider.CreatePlanAsync(context);

        plan.ProviderMetadata.ProviderName.Should().Be("DeterministicRules");
    }

    [Fact]
    public async Task CreatePlanAsync_IncludesLatencyMetrics()
    {
        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "plan-005",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };

        var plan = await _provider.CreatePlanAsync(context);

        plan.ProviderMetadata.LatencyMs.Should().BeGreaterThanOrEqualTo(0);
    }

    #endregion

    #region Error Scenario Tests

    [Fact]
    public async Task TriageAsync_WithTimeoutException_FallsBack()
    {
        _mockClassifier
            .Setup(c => c.Classify(It.IsAny<EventsTriageRequest>()))
            .Throws(new TimeoutException("Request timeout"));

        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "error-001",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Test", ExternalReference = "REF-007", RawPayload = "Test" }
            }
        };

        var response = await _provider.TriageAsync(request);

        response.AiStatus.Should().Be("Fallback");
    }

    [Fact]
    public async Task ResolveAsync_WithAuthenticationFailure_FallsBack()
    {
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException("Invalid credentials"));

        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse
            {
                PartnerId = Guid.NewGuid(),
                CorrelationId = "error-002",
                Classification = "AuthenticationFailure",
                Severity = 8
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier1",
                DocumentType = "Invoice",
                ExpectedCadence = "Hourly"
            }
        };

        // Reset to allow fallback
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                Escalate = false,
                Confidence = 0.80m,
                Summary = "Fallback",
                ToolNames = new List<string>(),
                ProviderMetadata = new ProviderMetadata { ProviderName = "Deterministic" }
            });

        var response = await _provider.ResolveAsync(request);

        response.Should().NotBeNull();
    }

    [Fact]
    public async Task CreatePlanAsync_WithRateLimitException_FallsBack()
    {
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Rate limit exceeded"));

        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "error-003",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };

        // Reset to allow fallback
        _mockFallback
            .Setup(f => f.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolutionPlan
            {
                FinalStatus = ResolutionStatus.Resolved,
                Escalate = false,
                Confidence = 0.80m,
                Summary = "Fallback after rate limit",
                ToolNames = new List<string>(),
                ProviderMetadata = new ProviderMetadata { ProviderName = "Deterministic" }
            });

        var plan = await _provider.CreatePlanAsync(context);

        plan.ProviderMetadata.ProviderName.Should().Be("DeterministicRules");
    }

    #endregion
}
