namespace TrueCommerce.Api.Application.Tools;

/// <summary>
/// Represents a single tool call invocation with parameters, execution details, and result.
/// This is used to track what tools were called, when, and what happened.
/// </summary>
public sealed class ToolCall
{
    /// <summary>
    /// The name of the tool being invoked (e.g., "check_partner_health").
    /// </summary>
    public string ToolName { get; set; } = string.Empty;

    /// <summary>
    /// Parameters passed to the tool, serialized as key-value pairs.
    /// Examples: { "partner_id": "123e4567", "days": 7 }
    /// </summary>
    public Dictionary<string, object> Parameters { get; set; } = [];

    /// <summary>
    /// When the tool execution started (UTC).
    /// </summary>
    public DateTime ExecutedAtUtc { get; set; }

    /// <summary>
    /// The result of the tool call, serialized as JSON.
    /// Examples: { "status": "operational", "health_score": 0.95 }
    /// </summary>
    public string Result { get; set; } = string.Empty;

    /// <summary>
    /// Error message if the tool call failed. Null if successful.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// How long the tool took to execute, in milliseconds.
    /// </summary>
    public int DurationMs { get; set; }

    /// <summary>
    /// Whether the tool executed successfully.
    /// </summary>
    public bool Success { get; set; }
}
