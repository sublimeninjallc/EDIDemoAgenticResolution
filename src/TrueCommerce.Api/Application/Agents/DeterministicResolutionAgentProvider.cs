using Microsoft.Extensions.Options;

namespace TrueCommerce.Api.Application.Agents;

public sealed class DeterministicResolutionAgentProvider : IResolutionAgentProvider
{
    private readonly FoundryRuntimeOptions _options;

    public DeterministicResolutionAgentProvider(IOptions<FoundryRuntimeOptions> options)
    {
        _options = options.Value;
    }

    public Task<ResolutionPlan> CreatePlanAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        var tools = new List<string>
        {
            "check_partner_health",
            "check_sync_history"
        };

        if (context.ErrorCategory is ErrorCategory.MappingFailure or ErrorCategory.AuthenticationFailure or ErrorCategory.InvalidSchema or ErrorCategory.UpstreamOutage or ErrorCategory.DelayedSync)
        {
            tools.Add("open_internal_ticket");
        }

        if (context.PartnerTier == PartnerTier.Tier1 || context.Severity >= 6)
        {
            tools.Add("notify_partner_outreach");
        }

        var escalate = context.Severity >= 7 || context.ErrorCategory is ErrorCategory.UpstreamOutage or ErrorCategory.AuthenticationFailure or ErrorCategory.InvalidSchema;
        if (escalate)
        {
            tools.Add("escalate_to_operations");
        }

        var finalStatus = escalate ? ResolutionStatus.Escalated : ResolutionStatus.Resolved;

        var summary = context.ErrorCategory switch
        {
            ErrorCategory.MissingAcknowledgement => "Deterministic agent selected partner health, sync history, and ticketing because the acknowledgement window was missed.",
            ErrorCategory.DelayedSync => "Deterministic agent selected partner health and sync history to compare the expected cadence against the observed state.",
            ErrorCategory.MappingFailure => "Deterministic agent selected mapping-related escalation because the canonical contract is not being satisfied.",
            ErrorCategory.ConnectorTimeout => "Deterministic agent selected health and retry-oriented actions because the connector exceeded its allowed window.",
            ErrorCategory.AuthenticationFailure => "Deterministic agent selected credential and escalation actions because the upstream identity path failed.",
            ErrorCategory.InvalidSchema => "Deterministic agent selected contract validation and escalation actions because the payload is structurally invalid.",
            ErrorCategory.UpstreamOutage => "Deterministic agent selected escalation immediately because the upstream dependency reported an outage.",
            ErrorCategory.DuplicatePayload => "Deterministic agent selected deduplication and ticketing because the same payload was observed multiple times.",
            ErrorCategory.DataQualityIssue => "Deterministic agent selected data-quality remediation because the payload is missing required business fields.",
            ErrorCategory.PartnerInactive => "Deterministic agent selected partner verification because the profile is inactive or paused.",
            ErrorCategory.RateLimited => "Deterministic agent selected backoff-oriented actions because the remote system is throttling requests.",
            _ => "Deterministic agent selected the default operational workflow because no stronger rule matched."
        };

        return Task.FromResult(new ResolutionPlan
        {
            FinalStatus = finalStatus,
            Escalate = escalate,
            Confidence = Math.Clamp(0.80m + (context.Severity * 0.01m), 0.75m, 0.96m),
            Summary = summary,
            ToolNames = tools,
            ProviderMetadata = new ProviderMetadata
            {
                ProviderName = "DeterministicRules",
                ModelName = string.IsNullOrWhiteSpace(_options.Deployment) ? "rules-engine" : _options.Deployment,
                ModelVersion = string.IsNullOrWhiteSpace(_options.ModelVersion) ? "rules-v1" : _options.ModelVersion,
                PromptVersion = string.IsNullOrWhiteSpace(_options.PromptVersion) ? "rules-v1" : _options.PromptVersion,
                FallbackReason = "None",
                LatencyMs = 0
            }
        });
    }
}
