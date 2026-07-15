using System.ComponentModel.DataAnnotations;

namespace TrueCommerce.Api.Domain.Entities;

public abstract class AuditedEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>
    /// Optimistic concurrency control token. Updated automatically by database on each change.
    /// Used to detect and prevent lost updates in concurrent scenarios.
    /// In SQL Server, this maps to a ROWVERSION column. In PostgreSQL, this maps to xmin.
    /// </summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }
}

public sealed class Partner : AuditedEntity
{
    public string PartnerCode { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
    public string PartnerTier { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public sealed class RawEvent : AuditedEntity
{
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string ExternalReference { get; set; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
    public string PayloadHash { get; set; } = string.Empty;
    public Guid? CanonicalEventId { get; set; }
    public string Status { get; set; } = "Pending";
}

public sealed class CanonicalEvent : AuditedEntity
{
    public Guid PartnerId { get; set; }
    public Guid RawEventId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public DateTimeOffset NormalizedAtUtc { get; set; }
    public string NormalizedPayloadJson { get; set; } = string.Empty;
    public string NormalizedSummary { get; set; } = string.Empty;
}

public sealed class TriagedEvent : AuditedEntity
{
    public Guid? CanonicalEventId { get; set; }
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string ErrorCategory { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string RemediationHint { get; set; } = string.Empty;
    public bool FallbackUsed { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public decimal Confidence { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string EvidenceJson { get; set; } = string.Empty;
}

public sealed class Anomaly : AuditedEntity
{
    public Guid PartnerId { get; set; }
    public Guid TriagedEventId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string AnomalyType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string Status { get; set; } = "Open";
    public string ResolutionStatus { get; set; } = "Open";
    public string? ResolutionOutcome { get; set; }
    public DateTimeOffset DetectedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public DateTimeOffset? LastObservedAtUtc { get; set; }
    public DateTimeOffset? TargetDueAtUtc { get; set; }
    public Guid? CurrentResolutionTraceId { get; set; }
}

public sealed class ResolutionTrace : AuditedEntity
{
    public Guid AnomalyId { get; set; }
    public Guid PartnerId { get; set; }
    public string ResolutionState { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string EscalationDecision { get; set; } = string.Empty;
    public decimal Confidence { get; set; }
    public string TraceSummary { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class ToolCallRecord : AuditedEntity
{
    public Guid ResolutionTraceId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string ToolAction { get; set; } = string.Empty;
    public string RequestJson { get; set; } = string.Empty;
    public string ResponseJson { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class BroadcasterSettings : AuditedEntity
{
    public bool IsEnabled { get; set; }
    public int IntervalSeconds { get; set; }
    public DateTimeOffset? LastRunAtUtc { get; set; }
    public DateTimeOffset? NextRunAtUtc { get; set; }
    public string ScenarioName { get; set; } = string.Empty;
}

public sealed class AuditLog : AuditedEntity
{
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
    public string? MetadataJson { get; set; }
    public DateTimeOffset ExecutedAtUtc { get; set; }
}
