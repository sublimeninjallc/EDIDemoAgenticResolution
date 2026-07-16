namespace TrueCommerce.Api.Application.DTOs;

/// <summary>
/// DTO for resolution trace history.
/// </summary>
public sealed class ResolutionHistoryDto
{
    public Guid Id { get; set; }
    public Guid AnomalyId { get; set; }
    public Guid PartnerId { get; set; }
    public string ResolutionState { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string EscalationDecision { get; set; } = string.Empty;
    public decimal Confidence { get; set; }
    public string TraceSummary { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string? PromptVersion { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public List<ToolCallSummaryDto> ToolCalls { get; set; } = [];
}

/// <summary>
/// DTO for tool call summary within resolution trace.
/// </summary>
public sealed class ToolCallSummaryDto
{
    public Guid Id { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string ToolAction { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}
