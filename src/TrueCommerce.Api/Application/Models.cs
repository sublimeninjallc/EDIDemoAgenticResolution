namespace TrueCommerce.Api.Application;

public sealed class EventsTriageRequest
{
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; set; }
    public List<TriageEventItem> Events { get; set; } = [];
}

public sealed class TriageEventItem
{
    public string EventType { get; set; } = string.Empty;
    public string ExternalReference { get; set; } = string.Empty;
    public string RawPayload { get; set; } = string.Empty;
    public Dictionary<string, string> Metadata { get; set; } = [];
}

public sealed class EventsTriageResponse
{
    public Guid Id { get; set; }
    public Guid? AnomalyId { get; set; }
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string Classification { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string Remediation { get; set; } = string.Empty;
    public string AiStatus { get; set; } = string.Empty;
    public string? FallbackReason { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = string.Empty;
    public decimal Confidence { get; set; }
    public List<NormalizedEvent> NormalizedEvents { get; set; } = [];
}

public sealed class NormalizedEvent
{
    public string EventType { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public string NormalizedSummary { get; set; } = string.Empty;
}

public sealed class AnomalyResolutionRequest
{
    public Guid AnomalyId { get; set; }
    public Guid PartnerId { get; set; }
    public EventsTriageResponse TriageResult { get; set; } = new();
    public BusinessContext BusinessContext { get; set; } = new();
    public string? OperatorInstructions { get; set; }
}

public sealed class BusinessContext
{
    public string PartnerTier { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string ExpectedCadence { get; set; } = string.Empty;

    /// <summary>Summary of the partner's recent sync behavior (e.g. "Daily syncs, last success 26h ago").</summary>
    public string HistoricalSyncPatterns { get; set; } = string.Empty;

    /// <summary>Last known operational status of the partner connection (e.g. "Active", "Inactive since 2026-07-14").</summary>
    public string LastKnownStatus { get; set; } = string.Empty;
}

public sealed class AnomalyResolutionResponse
{
    public Guid TraceId { get; set; }
    public string FinalStatus { get; set; } = string.Empty;
    public List<string> ActionsTaken { get; set; } = [];
    public List<string> ToolsInvoked { get; set; } = [];
    public string ReasoningSummary { get; set; } = string.Empty;
    public bool EscalationFlag { get; set; }
    public decimal Confidence { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = string.Empty;
    public string? FallbackReason { get; set; }
    public List<AgentToolCall> ToolCalls { get; set; } = [];
}

public sealed class AgentToolCall
{
    public string ToolName { get; set; } = string.Empty;
    public string Status { get; set; } = "InProgress";
    public Dictionary<string, object> Parameters { get; set; } = [];
    public Dictionary<string, object> Result { get; set; } = [];
    public DateTimeOffset ExecutedAtUtc { get; set; }
}

public sealed class PartnerProfile
{
    public Guid Id { get; set; }
    public string PartnerCode { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
    public string PartnerTier { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string ExpectedCadence { get; set; } = string.Empty;
    public DateTimeOffset LastSuccessfulSyncUtc { get; set; }
}

public sealed class OperationalEventRecord
{
    public Guid Id { get; set; }
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string SourceSystem { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string ExternalReference { get; set; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public string RawPayload { get; set; } = string.Empty;
    public string NormalizedSummary { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string Classification { get; set; } = string.Empty;
}

public sealed class AnomalySummary
{
    public Guid Id { get; set; }
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string AnomalyType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Severity { get; set; }
    public DateTimeOffset DetectedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public string ResolutionStatus { get; set; } = string.Empty;
    public string? ResolutionOutcome { get; set; }
    public string Summary { get; set; } = string.Empty;
}
