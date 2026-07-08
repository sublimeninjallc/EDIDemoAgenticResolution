namespace TrueCommerce.Api.Application.DTOs;

/// <summary>
/// DTO for agent tool call actions with detailed results.
/// Represents what the resolution agent is doing: health checks, tickets, notifications, escalations.
/// </summary>
public sealed class AgentActionDto
{
    public Guid Id { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset ExecutedAtUtc { get; set; }
    public int DurationMs { get; set; }
    public Dictionary<string, object> Result { get; set; } = [];
}
