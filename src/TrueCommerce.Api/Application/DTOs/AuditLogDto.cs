namespace TrueCommerce.Api.Application.DTOs;

public sealed class AuditLogDto
{
    public Guid Id { get; set; }
    public Guid? AnomalyId { get; set; }
    public Guid? TriagedEventId { get; set; }
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? InitialState { get; set; }
    public string? FinalState { get; set; }
    public string? LlmPromptSent { get; set; }
    public string? LlmResponseReceived { get; set; }
    public string? Reasoning { get; set; }
    public string? ToolName { get; set; }
    public string? ToolInput { get; set; }
    public string? ToolOutput { get; set; }
    public bool? Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset ExecutedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
