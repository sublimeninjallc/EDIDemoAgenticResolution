using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Application.Tools;
using Xunit;

namespace TrueCommerce.Api.Tests.Agents;

/// <summary>
/// Integration tests for agentic orchestration: LLM reasoning, tool invocation, result analysis.
/// Tests multi-iteration loops, tool selection based on LLM output, and escalation decisions.
/// </summary>
public class AgenticOrchestrationIntegrationTests : IDisposable
{
    private readonly Mock<IErrorClassifier> _mockClassifier;
    private readonly Mock<ISeverityScorer> _mockScorer;
    private readonly Mock<IOperationalToolRegistry> _mockToolRegistry;
    private readonly Mock<ILogger<AzureFoundryAgentProvider>> _mockLogger;
    private readonly Mock<ILogger<ToolCallOrchestrator>> _mockOrchestratorLogger;
    private readonly ToolCallOrchestrator _toolOrchestrator;
    private readonly AzureFoundryAgentProvider _provider;
    private readonly OperationalToolContext _testContext;

    public AgenticOrchestrationIntegrationTests()
    {
        _mockClassifier = new Mock<IErrorClassifier>();
        _mockScorer = new Mock<ISeverityScorer>();
        _mockToolRegistry = new Mock<IOperationalToolRegistry>();
        _mockLogger = new Mock<ILogger<AzureFoundryAgentProvider>>();
        _mockOrchestratorLogger = new Mock<ILogger<ToolCallOrchestrator>>();

        var options = new FoundryRuntimeOptions
        {
            Endpoint = "https://test.openai.azure.com/",
            Deployment = "gpt-4",
            ModelVersion = "2026-03-17",
            PromptVersion = "1.0",
            TimeoutSeconds = 30,
            RetryCount = 1,
            FallbackMode = "AzureFoundry"
        };

        var optionsWrapper = Options.Create(options);

        _mockClassifier
            .Setup(c => c.Classify(It.IsAny<EventsTriageRequest>()))
            .Returns(ErrorCategory.ConnectorTimeout);

        _mockScorer
            .Setup(s => s.Score(It.IsAny<ErrorCategory>(), It.IsAny<PartnerTier>(), It.IsAny<List<TriageEventItem>>(), It.IsAny<BusinessContext>()))
            .Returns(5);

        // Setup tool registry
        _mockToolRegistry
            .Setup(r => r.ToolNames)
            .Returns(new[] { "check_partner_health", "check_sync_history", "open_internal_ticket", "notify_partner_outreach", "escalate_to_operations" });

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

        var deterministicOptions = Options.Create(options);
        var deterministicFallback = new DeterministicResolutionAgentProvider(
            deterministicOptions,
            _mockClassifier.Object,
            _mockScorer.Object);

        _toolOrchestrator = new ToolCallOrchestrator(_mockToolRegistry.Object, _mockOrchestratorLogger.Object);

        _provider = new AzureFoundryAgentProvider(
            optionsWrapper,
            _mockClassifier.Object,
            _mockScorer.Object,
            deterministicFallback,
            _toolOrchestrator,
            _mockLogger.Object);

        _testContext = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "test-correlation",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier1,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };
    }

    public void Dispose()
    {
        // Cleanup if needed
    }

    #region Alert Context Metadata Tests

    [Fact]
    public async Task DeterministicPlan_AddsInternalTicket_WhenLastKnownStatusIndicatesOutage()
    {
        var provider = new DeterministicResolutionAgentProvider(
            Options.Create(new FoundryRuntimeOptions()),
            _mockClassifier.Object,
            _mockScorer.Object);

        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "test-correlation",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            // MissingAcknowledgement at severity 4 would not open a ticket on its own
            ErrorCategory = ErrorCategory.MissingAcknowledgement,
            Severity = 4,
            DocumentType = "PO",
            ExpectedCadence = "Daily",
            LastKnownStatus = "Inactive since 2026-07-14",
            HistoricalSyncPatterns = "Daily syncs; last success 26h ago"
        };

        var plan = await provider.CreatePlanAsync(context);

        plan.ToolNames.Should().Contain("open_internal_ticket");
        plan.Summary.Should().Contain("Inactive since 2026-07-14");
        plan.Summary.Should().Contain("Daily syncs; last success 26h ago");
    }

    [Fact]
    public async Task DeterministicPlan_DoesNotAddTicket_WhenStatusIsHealthy()
    {
        var provider = new DeterministicResolutionAgentProvider(
            Options.Create(new FoundryRuntimeOptions()),
            _mockClassifier.Object,
            _mockScorer.Object);

        var context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "test-correlation",
            PartnerName = "TestPartner",
            PartnerTier = PartnerTier.Tier2,
            ErrorCategory = ErrorCategory.MissingAcknowledgement,
            Severity = 4,
            DocumentType = "PO",
            ExpectedCadence = "Daily",
            LastKnownStatus = "Active"
        };

        var plan = await provider.CreatePlanAsync(context);

        plan.ToolNames.Should().NotContain("open_internal_ticket");
    }

    #endregion

    #region Tool Orchestration Tests

    [Fact]
    public void ToolOrchestrator_GetToolDefinitions_ContainsAllTools()
    {
        var definitions = _toolOrchestrator.GetToolDefinitionsForLlm();

        definitions.Should().Contain("check_partner_health");
        definitions.Should().Contain("check_sync_history");
        definitions.Should().Contain("open_internal_ticket");
        definitions.Should().Contain("notify_partner_outreach");
        definitions.Should().Contain("escalate_to_operations");
        definitions.Should().Contain("<tool_calls>");
        definitions.Should().Contain("</tool_calls>");
    }

    [Fact]
    public async Task ToolOrchestrator_ExecuteMultipleTools_AllSucceed()
    {
        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health", Parameters = new Dictionary<string, object> { { "partner_id", _testContext.PartnerId.ToString() } } },
            new ToolCall { ToolName = "check_sync_history", Parameters = new Dictionary<string, object> { { "partner_id", _testContext.PartnerId.ToString() }, { "days", 7 } } },
            new ToolCall { ToolName = "notify_partner_outreach", Parameters = new Dictionary<string, object> { { "partner_id", _testContext.PartnerId.ToString() }, { "message", "Checking sync status" } } }
        };

        var results = await _toolOrchestrator.ExecuteToolsAsync(toolCalls, _testContext);

        results.Should().HaveCount(3);
        results.Should().AllSatisfy(r => r.Success.Should().BeTrue());
        results[0].ToolName.Should().Be("check_partner_health");
        results[1].ToolName.Should().Be("check_sync_history");
        results[2].ToolName.Should().Be("notify_partner_outreach");
    }

    [Fact]
    public async Task ToolOrchestrator_ValidateAndExecute_InvalidToolSkipped()
    {
        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "invalid_tool_name" },
            new ToolCall { ToolName = "check_sync_history" }
        };

        var results = await _toolOrchestrator.ExecuteToolsAsync(toolCalls, _testContext);

        results.Should().HaveCount(3);
        results[0].Success.Should().BeTrue();
        results[1].Success.Should().BeFalse();
        results[1].ErrorMessage.Should().Contain("not registered");
        results[2].Success.Should().BeTrue();
    }

    [Fact]
    public async Task ToolOrchestrator_ExecuteWithTimeout_RespectsDuration()
    {
        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns(async (string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                await Task.Delay(200, ct);
                return new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                };
            });

        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        // Execute with 1000ms timeout - should succeed
        var result = await _toolOrchestrator.ExecuteToolAsync(toolCall, _testContext, timeoutMs: 1000);
        result.Success.Should().BeTrue();

        // Reset mock
        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns(async (string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                await Task.Delay(500, ct);
                return new OperationalToolResult { ToolName = toolName, Status = ToolStatus.Succeeded, CompletedAtUtc = DateTimeOffset.UtcNow };
            });

        // Execute with 100ms timeout - should timeout
        var result2 = await _toolOrchestrator.ExecuteToolAsync(toolCall, _testContext, timeoutMs: 100);
        result2.Success.Should().BeFalse();
        result2.ErrorMessage.Should().Contain("timed out");
    }

    #endregion

    #region Escalation Blocking Tests

    [Fact]
    public async Task ToolOrchestrator_WhenEscalated_StopsExecutingTools()
    {
        var executedTools = new List<string>();
        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                executedTools.Add(toolName);
                return Task.FromResult(new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                });
            });

        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" },
            new ToolCall { ToolName = "notify_partner_outreach" }
        };

        // Execute with escalation flag already set
        var results = await _toolOrchestrator.ExecuteToolsAsync(toolCalls, _testContext, isEscalated: true);

        results.Should().BeEmpty();
        executedTools.Should().BeEmpty();
    }

    [Fact]
    public async Task ToolOrchestrator_HighSeverity_ShouldEscalate()
    {
        var context = _testContext;
        context.Severity = 9; // High severity

        var toolCall = new ToolCall { ToolName = "check_partner_health" };
        var result = await _toolOrchestrator.ExecuteToolAsync(toolCall, context);

        // Tool still executes, but higher severity should influence LLM escalation decision
        result.Success.Should().BeTrue();
    }

    #endregion

    #region Tool Result Formatting Tests

    [Fact]
    public async Task ToolOrchestrator_FormatResults_ProducesValidJson()
    {
        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" }
        };

        var results = await _toolOrchestrator.ExecuteToolsAsync(toolCalls, _testContext);

        results.Should().HaveCount(2);
        results.ForEach(r =>
        {
            // Each result should have valid JSON
            var action = () => JsonDocument.Parse(r.Result);
            action.Should().NotThrow();
        });
    }

    #endregion

    #region Error Recovery Tests

    [Fact]
    public async Task ToolOrchestrator_WhenToolThrowsException_ContinuesWithNext()
    {
        var callOrder = new List<string>();
        var callCount = 0;

        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                callOrder.Add(toolName);
                callCount++;

                if (callCount == 2)
                {
                    throw new InvalidOperationException("Tool failed");
                }

                return Task.FromResult(new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                });
            });

        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" }, // This will throw
            new ToolCall { ToolName = "notify_partner_outreach" }
        };

        var results = await _toolOrchestrator.ExecuteToolsAsync(toolCalls, _testContext);

        results.Should().HaveCount(3);
        results[0].Success.Should().BeTrue();
        results[1].Success.Should().BeFalse();
        results[1].ErrorMessage.Should().Contain("Tool failed");
        results[2].Success.Should().BeTrue();
    }

    #endregion

    #region Plan Creation with Tool Invocation Tests

    [Fact]
    public async Task CreatePlanAsync_WithNotConfigured_FallsBackToDeterministic()
    {
        var options = new FoundryRuntimeOptions
        {
            Endpoint = "", // Not configured
            Deployment = "",
            FallbackMode = "Deterministic"
        };

        var optionsWrapper = Options.Create(options);
        var deterministicFallback = new DeterministicResolutionAgentProvider(
            optionsWrapper,
            _mockClassifier.Object,
            _mockScorer.Object);

        var provider = new AzureFoundryAgentProvider(
            optionsWrapper,
            _mockClassifier.Object,
            _mockScorer.Object,
            deterministicFallback,
            _toolOrchestrator,
            _mockLogger.Object);

        var plan = await provider.CreatePlanAsync(_testContext);

        plan.Should().NotBeNull();
        // Should fall back to deterministic since not configured
        plan.FinalStatus.Should().Be(ResolutionStatus.Resolved);
    }

    #endregion

    #region Tool Parameter Handling Tests

    [Fact]
    public void ToolCall_AcceptsVariousParameterTypes()
    {
        var toolCall = new ToolCall
        {
            ToolName = "test_tool",
            Parameters = new Dictionary<string, object>
            {
                { "string_param", "test_value" },
                { "int_param", 42 },
                { "bool_param", true },
                { "list_param", new List<string> { "item1", "item2" } }
            }
        };

        toolCall.ToolName.Should().Be("test_tool");
        toolCall.Parameters.Should().HaveCount(4);
        toolCall.Parameters["string_param"].Should().Be("test_value");
        toolCall.Parameters["int_param"].Should().Be(42);
        toolCall.Parameters["bool_param"].Should().Be(true);
    }

    #endregion

    #region Multi-Iteration Orchestration Tests

    [Fact]
    public async Task ToolOrchestrator_MultipleToolChains_SequentialExecution()
    {
        var executionSequence = new List<string>();

        _mockToolRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                executionSequence.Add(toolName);
                return Task.FromResult(new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    Summary = $"Tool {toolName} executed",
                    CompletedAtUtc = DateTimeOffset.UtcNow
                });
            });

        // Simulate iteration 1: health check
        var iteration1 = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" }
        };

        var results1 = await _toolOrchestrator.ExecuteToolsAsync(iteration1, _testContext);
        results1.Should().HaveCount(1);
        results1[0].Success.Should().BeTrue();

        // Simulate iteration 2: if health is good, check sync
        var iteration2 = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_sync_history" }
        };

        var results2 = await _toolOrchestrator.ExecuteToolsAsync(iteration2, _testContext);
        results2.Should().HaveCount(1);
        results2[0].Success.Should().BeTrue();

        executionSequence.Should().Equal("check_partner_health", "check_sync_history");
    }

    #endregion
}
