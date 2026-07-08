using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace TrueCommerce.Api.Application.Tools;

/// <summary>
/// Orchestrates the execution of operational tools with safety guarantees:
/// - Validates tool names against registry
/// - Executes tools with timeout protection
/// - Captures results for LLM consumption
/// - Handles errors gracefully without crashing
/// - Logs all orchestration steps
/// </summary>
public sealed class ToolCallOrchestrator
{
    private readonly IOperationalToolRegistry _toolRegistry;
    private readonly ILogger<ToolCallOrchestrator> _logger;
    private const int DefaultTimeoutMs = 5000;

    public ToolCallOrchestrator(
        IOperationalToolRegistry toolRegistry,
        ILogger<ToolCallOrchestrator> logger)
    {
        _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Gets all available tool names that can be invoked.
    /// </summary>
    public IReadOnlyCollection<string> GetAvailableToolNames()
    {
        return _toolRegistry.ToolNames;
    }

    /// <summary>
    /// Gets formatted tool definitions for inclusion in LLM prompts.
    /// Tells the LLM what tools are available and how to invoke them.
    /// </summary>
    public string GetToolDefinitionsForLlm()
    {
        var toolNames = GetAvailableToolNames().OrderBy(n => n).ToList();

        return """
            Available tools (respond with tool calls in JSON format):

            1. check_partner_health
               Parameters: partner_id (string)
               Description: Checks if a partner is operational or degraded

            2. check_sync_history
               Parameters: partner_id (string), days (int, default: 7)
               Description: Reviews recent sync events for a partner

            3. open_internal_ticket
               Parameters: partner_id (string), issue (string)
               Description: Creates an internal support ticket for investigation

            4. notify_partner_outreach
               Parameters: partner_id (string), message (string)
               Description: Sends outreach notification to partner

            5. escalate_to_operations
               Parameters: partner_id (string), reason (string)
               Description: Escalates issue to operations team

            To invoke tools, respond with valid JSON in this exact format:
            <tool_calls>
            [
              {"tool": "check_partner_health", "partner_id": "xxx"},
              {"tool": "check_sync_history", "partner_id": "xxx", "days": 7},
              {"tool": "open_internal_ticket", "partner_id": "xxx", "issue": "..."}
            ]
            </tool_calls>

            If you don't need to call any tools, respond with:
            <tool_calls>[]</tool_calls>
            """;
    }

    /// <summary>
    /// Validates a tool call before execution.
    /// Returns true if the tool exists and is safe to invoke.
    /// </summary>
    public bool ValidateToolCall(ToolCall toolCall)
    {
        if (string.IsNullOrWhiteSpace(toolCall.ToolName))
        {
            _logger.LogWarning("Tool call has empty tool name");
            return false;
        }

        var availableTools = GetAvailableToolNames();
        var isValid = availableTools.Contains(toolCall.ToolName, StringComparer.OrdinalIgnoreCase);

        if (!isValid)
        {
            _logger.LogWarning("Tool '{ToolName}' not found in registry. Available tools: {AvailableTools}",
                toolCall.ToolName,
                string.Join(", ", availableTools));
        }

        return isValid;
    }

    /// <summary>
    /// Executes a single tool call with timeout protection.
    /// Captures result, duration, and any errors that occur.
    /// </summary>
    public async Task<ToolCall> ExecuteToolAsync(
        ToolCall toolCall,
        OperationalToolContext context,
        int timeoutMs = DefaultTimeoutMs,
        CancellationToken cancellationToken = default)
    {
        if (!ValidateToolCall(toolCall))
        {
            toolCall.Success = false;
            toolCall.ErrorMessage = $"Tool '{toolCall.ToolName}' is not registered";
            toolCall.ExecutedAtUtc = DateTime.UtcNow;
            toolCall.DurationMs = 0;
            _logger.LogWarning("Skipping unregistered tool: {ToolName}", toolCall.ToolName);
            return toolCall;
        }

        var sw = Stopwatch.StartNew();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));

        try
        {
            _logger.LogInformation("Executing tool '{ToolName}' with parameters: {Parameters}",
                toolCall.ToolName,
                JsonSerializer.Serialize(toolCall.Parameters));

            var result = await _toolRegistry.ExecuteAsync(toolCall.ToolName, context, cts.Token);

            sw.Stop();
            toolCall.ExecutedAtUtc = DateTime.UtcNow;
            toolCall.DurationMs = (int)sw.ElapsedMilliseconds;
            toolCall.Success = result.Status == ToolStatus.Succeeded;
            toolCall.Result = FormatToolResult(result);

            _logger.LogInformation(
                "Tool '{ToolName}' completed in {DurationMs}ms with status {Status}",
                toolCall.ToolName,
                toolCall.DurationMs,
                result.Status);

            return toolCall;
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            toolCall.ExecutedAtUtc = DateTime.UtcNow;
            toolCall.DurationMs = (int)sw.ElapsedMilliseconds;
            toolCall.Success = false;
            toolCall.ErrorMessage = $"Tool execution timed out after {timeoutMs}ms";

            _logger.LogWarning(
                "Tool '{ToolName}' timed out after {TimeoutMs}ms",
                toolCall.ToolName,
                timeoutMs);

            return toolCall;
        }
        catch (Exception ex)
        {
            sw.Stop();
            toolCall.ExecutedAtUtc = DateTime.UtcNow;
            toolCall.DurationMs = (int)sw.ElapsedMilliseconds;
            toolCall.Success = false;
            toolCall.ErrorMessage = ex.Message;

            _logger.LogError(ex,
                "Tool '{ToolName}' threw exception: {ErrorMessage}",
                toolCall.ToolName,
                ex.Message);

            return toolCall;
        }
        finally
        {
            cts.Dispose();
        }
    }

    /// <summary>
    /// Executes multiple tool calls sequentially with timeout protection on each.
    /// Stops if escalation is triggered.
    /// </summary>
    public async Task<List<ToolCall>> ExecuteToolsAsync(
        List<ToolCall> toolCalls,
        OperationalToolContext context,
        bool isEscalated = false,
        int timeoutMs = DefaultTimeoutMs,
        CancellationToken cancellationToken = default)
    {
        var results = new List<ToolCall>();

        foreach (var toolCall in toolCalls)
        {
            // Stop executing tools if we've already decided to escalate
            if (isEscalated)
            {
                _logger.LogInformation(
                    "Escalation flag set, stopping further tool execution. Skipping tool '{ToolName}'",
                    toolCall.ToolName);
                break;
            }

            var result = await ExecuteToolAsync(toolCall, context, timeoutMs, cancellationToken);
            results.Add(result);
        }

        return results;
    }

    /// <summary>
    /// Formats a tool result for consumption by the LLM.
    /// Converts OperationalToolResult to JSON for easier parsing.
    /// </summary>
    private string FormatToolResult(OperationalToolResult result)
    {
        try
        {
            var formatted = new
            {
                tool_name = result.ToolName,
                status = result.Status.ToString(),
                summary = result.Summary,
                completed_at = result.CompletedAtUtc.ToString("O")
            };

            return JsonSerializer.Serialize(formatted);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to format tool result for {ToolName}", result.ToolName);
            return JsonSerializer.Serialize(new { error = "Failed to serialize result" });
        }
    }
}
