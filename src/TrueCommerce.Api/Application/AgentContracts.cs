namespace TrueCommerce.Api.Application;

public enum ErrorCategory
{
    MissingAcknowledgement,
    DelayedSync,
    MappingFailure,
    ConnectorTimeout,
    AuthenticationFailure,
    InvalidSchema,
    UpstreamOutage,
    DuplicatePayload,
    DataQualityIssue,
    PartnerInactive,
    RateLimited,
    Unknown
}

public enum PartnerTier
{
    Tier1,
    Tier2,
    Tier3
}

public enum FallbackReason
{
    None,
    ProviderUnavailable,
    Timeout,
    InvalidOutput,
    PolicyRejected,
    SchemaValidationFailed
}

public enum ResolutionStatus
{
    Resolved,
    Escalated,
    Blocked,
    Deferred
}

public enum ToolStatus
{
    Succeeded,
    Failed,
    TimedOut,
    Skipped
}

public sealed class FoundryRuntimeOptions
{
    public const string SectionName = "Foundry";

    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Project { get; set; } = string.Empty;
    public string Deployment { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = "2026-03-17";
    public string PromptVersion { get; set; } = "1.0";
    public int TimeoutSeconds { get; set; } = 30;
    public int RetryCount { get; set; } = 1;
    public string FallbackMode { get; set; } = "Deterministic";
}

public sealed class ModelMetadata
{
    public string ProviderName { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = string.Empty;
}

public sealed class ProviderMetadata
{
    public string ProviderName { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public string PromptVersion { get; set; } = string.Empty;
    public string FallbackReason { get; set; } = string.Empty;
    public int LatencyMs { get; set; }
}

public sealed class ResolutionPlan
{
    public ResolutionStatus FinalStatus { get; set; }
    public bool Escalate { get; set; }
    public decimal Confidence { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<string> ToolNames { get; set; } = [];
    public ProviderMetadata ProviderMetadata { get; set; } = new();
}

public sealed class OperationalToolContext
{
    public Guid PartnerId { get; set; }
    public Guid AnomalyId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string PartnerName { get; set; } = string.Empty;
    public PartnerTier PartnerTier { get; set; }
    public ErrorCategory ErrorCategory { get; set; }
    public int Severity { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string ExpectedCadence { get; set; } = string.Empty;
    public string HistoricalSyncPatterns { get; set; } = string.Empty;
    public string LastKnownStatus { get; set; } = string.Empty;
}

public sealed class OperationalToolResult
{
    public string ToolName { get; set; } = string.Empty;
    public ToolStatus Status { get; set; }
    public string Summary { get; set; } = string.Empty;
    public DateTimeOffset CompletedAtUtc { get; set; }
}
