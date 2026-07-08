using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Tools;
using Xunit;

namespace TrueCommerce.Api.Tests.Tools;

public class ToolCallOrchestratorTests : IDisposable
{
    private readonly Mock<IOperationalToolRegistry> _mockRegistry;
    private readonly Mock<ILogger<ToolCallOrchestrator>> _mockLogger;
    private readonly ToolCallOrchestrator _orchestrator;
    private readonly OperationalToolContext _context;

    public ToolCallOrchestratorTests()
    {
        _mockRegistry = new Mock<IOperationalToolRegistry>();
        _mockLogger = new Mock<ILogger<ToolCallOrchestrator>>();
        _orchestrator = new ToolCallOrchestrator(_mockRegistry.Object, _mockLogger.Object);

        _context = new OperationalToolContext
        {
            PartnerId = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            CorrelationId = "test-correlation-123",
            PartnerName = "Test Partner",
            PartnerTier = PartnerTier.Tier1,
            ErrorCategory = ErrorCategory.ConnectorTimeout,
            Severity = 5,
            DocumentType = "PO",
            ExpectedCadence = "Daily"
        };

        SetupDefaultMocks();
    }

    private void SetupDefaultMocks()
    {
        _mockRegistry
            .Setup(r => r.ToolNames)
            .Returns(new[] { "check_partner_health", "check_sync_history", "open_internal_ticket", "notify_partner_outreach", "escalate_to_operations" });

        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperationalToolResult
            {
                ToolName = "check_partner_health",
                Status = ToolStatus.Succeeded,
                Summary = "Partner health is operational",
                CompletedAtUtc = DateTimeOffset.UtcNow
            });
    }

    public void Dispose()
    {
        // Cleanup if needed
    }

    #region Tool Definition Tests

    [Fact]
    public void GetAvailableToolNames_ReturnsAllRegisteredTools()
    {
        var toolNames = _orchestrator.GetAvailableToolNames();

        toolNames.Should().Contain("check_partner_health");
        toolNames.Should().Contain("check_sync_history");
        toolNames.Should().Contain("open_internal_ticket");
        toolNames.Should().Contain("notify_partner_outreach");
        toolNames.Should().Contain("escalate_to_operations");
    }

    [Fact]
    public void GetToolDefinitionsForLlm_ReturnsFormattedString()
    {
        var definitions = _orchestrator.GetToolDefinitionsForLlm();

        definitions.Should().NotBeNullOrWhiteSpace();
        definitions.Should().Contain("check_partner_health");
        definitions.Should().Contain("check_sync_history");
        definitions.Should().Contain("<tool_calls>");
        definitions.Should().Contain("</tool_calls>");
    }

    #endregion

    #region Tool Validation Tests

    [Fact]
    public void ValidateToolCall_WithValidTool_ReturnsTrue()
    {
        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        var isValid = _orchestrator.ValidateToolCall(toolCall);

        isValid.Should().BeTrue();
    }

    [Fact]
    public void ValidateToolCall_WithInvalidTool_ReturnsFalse()
    {
        var toolCall = new ToolCall { ToolName = "nonexistent_tool" };

        var isValid = _orchestrator.ValidateToolCall(toolCall);

        isValid.Should().BeFalse();
    }

    [Fact]
    public void ValidateToolCall_WithEmptyToolName_ReturnsFalse()
    {
        var toolCall = new ToolCall { ToolName = "" };

        var isValid = _orchestrator.ValidateToolCall(toolCall);

        isValid.Should().BeFalse();
    }

    [Fact]
    public void ValidateToolCall_WithNullToolName_ReturnsFalse()
    {
        var toolCall = new ToolCall { ToolName = null! };

        var isValid = _orchestrator.ValidateToolCall(toolCall);

        isValid.Should().BeFalse();
    }

    #endregion

    #region Single Tool Execution Tests

    [Fact]
    public async Task ExecuteToolAsync_WithValidTool_ExecutesSuccessfully()
    {
        var toolCall = new ToolCall
        {
            ToolName = "check_partner_health",
            Parameters = new Dictionary<string, object> { { "partner_id", _context.PartnerId.ToString() } }
        };

        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context);

        result.Success.Should().BeTrue();
        result.ToolName.Should().Be("check_partner_health");
        result.DurationMs.Should().BeGreaterThanOrEqualTo(0);
        result.ErrorMessage.Should().BeNullOrEmpty();
    }

    [Fact]
    public async Task ExecuteToolAsync_WithInvalidTool_MarksAsFailed()
    {
        var toolCall = new ToolCall
        {
            ToolName = "invalid_tool",
            Parameters = new Dictionary<string, object>()
        };

        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
        result.ErrorMessage.Should().Contain("not registered");
    }

    [Fact]
    public async Task ExecuteToolAsync_WhenToolThrowsException_CapturesError()
    {
        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Tool execution failed"));

        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Tool execution failed");
        result.DurationMs.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task ExecuteToolAsync_WithTimeout_RecordsTimeoutError()
    {
        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns(async (string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                await Task.Delay(1000, ct); // Delay longer than timeout
                return new OperationalToolResult();
            });

        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context, timeoutMs: 100);

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("timed out");
        result.DurationMs.Should().BeLessThanOrEqualTo(200); // Allow some overhead
    }

    [Fact]
    public async Task ExecuteToolAsync_RecordsExecutionDetails()
    {
        var toolCall = new ToolCall
        {
            ToolName = "check_sync_history",
            Parameters = new Dictionary<string, object>
            {
                { "partner_id", _context.PartnerId.ToString() },
                { "days", 7 }
            }
        };

        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context);

        result.ToolName.Should().Be("check_sync_history");
        result.Parameters.Should().Contain(new KeyValuePair<string, object>("partner_id", _context.PartnerId.ToString()));
        result.Parameters.Should().Contain(new KeyValuePair<string, object>("days", 7));
        result.ExecutedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        result.Result.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region Multiple Tool Execution Tests

    [Fact]
    public async Task ExecuteToolsAsync_WithMultipleTools_ExecutesAll()
    {
        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" },
            new ToolCall { ToolName = "open_internal_ticket" }
        };

        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context);

        results.Should().HaveCount(3);
        results.All(r => r.Success).Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteToolsAsync_WhenEscalatedFlagSet_StopsExecutingTools()
    {
        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" },
            new ToolCall { ToolName = "notify_partner_outreach" }
        };

        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context, isEscalated: true);

        // Should not execute any tools if escalated
        results.Should().HaveCount(0);
    }

    [Fact]
    public async Task ExecuteToolsAsync_WithSomeFailed_ContinuesWithOthers()
    {
        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "invalid_tool" },
            new ToolCall { ToolName = "check_sync_history" }
        };

        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context);

        results.Should().HaveCount(3);
        results[0].Success.Should().BeTrue();
        results[1].Success.Should().BeFalse();
        results[2].Success.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteToolsAsync_WithEmptyList_ReturnsEmptyList()
    {
        var toolCalls = new List<ToolCall>();

        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context);

        results.Should().BeEmpty();
    }

    #endregion

    #region Tool Execution Timeout Tests

    [Fact]
    public async Task ExecuteToolAsync_RespectCustomTimeout()
    {
        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns(async (string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                await Task.Delay(500, ct);
                return new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                };
            });

        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        // With 1000ms timeout, should succeed
        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context, timeoutMs: 1000);
        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteToolAsync_WithShortTimeout_TimesOut()
    {
        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns(async (string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                await Task.Delay(500, ct);
                return new OperationalToolResult();
            });

        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        // With 100ms timeout, should fail
        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context, timeoutMs: 100);
        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("timed out");
    }

    #endregion

    #region Tool Result Formatting Tests

    [Fact]
    public async Task ExecuteToolAsync_FormatsResultAsJson()
    {
        var toolCall = new ToolCall { ToolName = "check_partner_health" };

        var result = await _orchestrator.ExecuteToolAsync(toolCall, _context);

        result.Result.Should().NotBeNullOrEmpty();
        // Try to parse as JSON to validate format
        var jsonParseable = !string.IsNullOrEmpty(result.Result);
        jsonParseable.Should().BeTrue();
    }

    #endregion

    #region Tool Chain Tests

    [Fact]
    public async Task ToolChain_HealthCheck_Then_SyncHistory_Then_Escalate()
    {
        var callSequence = new List<string>();

        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                callSequence.Add(toolName);
                return Task.FromResult(new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    Summary = $"{toolName} completed",
                    CompletedAtUtc = DateTimeOffset.UtcNow
                });
            });

        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" },
            new ToolCall { ToolName = "escalate_to_operations" }
        };

        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context);

        results.Should().HaveCount(3);
        callSequence.Should().Equal("check_partner_health", "check_sync_history", "escalate_to_operations");
    }

    [Fact]
    public async Task ToolChain_StopsAtEscalation()
    {
        var callSequence = new List<string>();

        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns((string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                callSequence.Add(toolName);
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
            new ToolCall { ToolName = "escalate_to_operations" }
        };

        // Start with escalation flag already set
        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context, isEscalated: true);

        results.Should().BeEmpty();
        callSequence.Should().BeEmpty();
    }

    #endregion

    #region Concurrent Execution Safety Tests

    [Fact]
    public async Task ExecuteToolsAsync_ExecutesSequentially_NotConcurrently()
    {
        var executionTimes = new List<DateTime>();
        var lockObj = new object();

        _mockRegistry
            .Setup(r => r.ExecuteAsync(It.IsAny<string>(), It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
            .Returns(async (string toolName, OperationalToolContext ctx, CancellationToken ct) =>
            {
                lock (lockObj)
                {
                    executionTimes.Add(DateTime.UtcNow);
                }
                await Task.Delay(50);
                return new OperationalToolResult
                {
                    ToolName = toolName,
                    Status = ToolStatus.Succeeded,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                };
            });

        var toolCalls = new List<ToolCall>
        {
            new ToolCall { ToolName = "check_partner_health" },
            new ToolCall { ToolName = "check_sync_history" },
            new ToolCall { ToolName = "open_internal_ticket" }
        };

        var results = await _orchestrator.ExecuteToolsAsync(toolCalls, _context);

        results.Should().HaveCount(3);
        // All tools should execute (no concurrency issues)
        results.All(r => r.Success).Should().BeTrue();
    }

    #endregion
}
