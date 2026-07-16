using Microsoft.Extensions.Options;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;

namespace TrueCommerce.Api.Application.Agents;

public sealed class DeterministicResolutionAgentProvider : IResolutionAgentProvider
{
    private readonly FoundryRuntimeOptions _options;
    private readonly IErrorClassifier _classifier;
    private readonly ISeverityScorer _scorer;

    public DeterministicResolutionAgentProvider(IOptions<FoundryRuntimeOptions> options, IErrorClassifier classifier, ISeverityScorer scorer)
    {
        _options = options.Value;
        _classifier = classifier;
        _scorer = scorer;
    }

    public Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        var classification = _classifier.Classify(request);
        var tier = PartnerTier.Tier2;
        var severity = _scorer.Score(classification, tier, request.Events, new BusinessContext());

        var response = new EventsTriageResponse
        {
            PartnerId = request.PartnerId,
            CorrelationId = request.CorrelationId,
            Classification = classification.ToString(),
            Severity = severity,
            Remediation = GetRemediationForCategory(classification),
            AiStatus = "Fallback",
            FallbackReason = "DeterministicFallback",
            ProviderName = "DeterministicRules",
            ModelName = _options.Deployment,
            ModelVersion = _options.ModelVersion,
            PromptVersion = _options.PromptVersion,
            Confidence = 0.80m,
            NormalizedEvents = request.Events.Select(e => new NormalizedEvent
            {
                EventType = e.EventType,
                SourceFormat = request.SourceFormat,
                NormalizedSummary = $"Event: {e.EventType}"
            }).ToList()
        };

        return Task.FromResult(response);
    }

    public async Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default)
    {
        ErrorCategory classification;
        try
        {
            classification = Enum.Parse<ErrorCategory>(request.TriageResult.Classification, ignoreCase: true);
        }
        catch (ArgumentException)
        {
            classification = ErrorCategory.Unknown;
        }
        catch (Exception)
        {
            classification = ErrorCategory.Unknown;
        }

        var tierString = (request.BusinessContext?.PartnerTier ?? "Tier2") ?? "Tier2";
        PartnerTier partnerTier;
        try
        {
            partnerTier = Enum.Parse<PartnerTier>(tierString.Replace("Tier", ""), ignoreCase: true);
        }
        catch
        {
            partnerTier = PartnerTier.Tier3;
        }

        var context = new OperationalToolContext
        {
            PartnerId = request.PartnerId,
            AnomalyId = request.AnomalyId,
            CorrelationId = request.TriageResult.CorrelationId,
            PartnerName = request.PartnerId.ToString(),
            PartnerTier = partnerTier,
            ErrorCategory = classification,
            Severity = request.TriageResult.Severity,
            DocumentType = request.BusinessContext?.DocumentType ?? string.Empty,
            ExpectedCadence = request.BusinessContext?.ExpectedCadence ?? string.Empty
        };

        var plan = await CreatePlanAsync(context, cancellationToken);

        var response = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            FinalStatus = plan.FinalStatus.ToString(),
            ActionsTaken = plan.ToolNames,
            ToolsInvoked = plan.ToolNames,
            ReasoningSummary = plan.Summary,
            EscalationFlag = plan.Escalate,
            Confidence = plan.Confidence,
            ProviderName = plan.ProviderMetadata.ProviderName,
            ModelName = plan.ProviderMetadata.ModelName,
            ModelVersion = plan.ProviderMetadata.ModelVersion,
            PromptVersion = plan.ProviderMetadata.PromptVersion,
            FallbackReason = plan.ProviderMetadata.FallbackReason
        };

        return response;
    }

    private string GetRemediationForCategory(ErrorCategory category)
    {
        return category switch
        {
            ErrorCategory.MissingAcknowledgement => "Check partner health and verify acknowledgement timing.",
            ErrorCategory.DelayedSync => "Verify sync schedule and partner connectivity.",
            ErrorCategory.ConnectorTimeout => "Retry connection or escalate to operations.",
            ErrorCategory.AuthenticationFailure => "Verify credentials and escalate if needed.",
            ErrorCategory.InvalidSchema => "Validate payload schema against expected contract.",
            ErrorCategory.UpstreamOutage => "Escalate to partner or wait for upstream recovery.",
            _ => "Standard operational review required."
        };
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

        // A partner already known to be down or degraded warrants a ticket even when
        // the classification alone would not open one.
        var statusIndicatesOutage = !string.IsNullOrWhiteSpace(context.LastKnownStatus)
            && (context.LastKnownStatus.Contains("inactive", StringComparison.OrdinalIgnoreCase)
                || context.LastKnownStatus.Contains("degraded", StringComparison.OrdinalIgnoreCase)
                || context.LastKnownStatus.Contains("down", StringComparison.OrdinalIgnoreCase));
        if (statusIndicatesOutage && !tools.Contains("open_internal_ticket"))
        {
            tools.Add("open_internal_ticket");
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

        // Surface the contextual metadata the plan was based on in the reasoning trace.
        if (!string.IsNullOrWhiteSpace(context.LastKnownStatus))
        {
            summary += $" Last known status: {context.LastKnownStatus}.";
        }
        if (!string.IsNullOrWhiteSpace(context.HistoricalSyncPatterns))
        {
            summary += $" Sync history: {context.HistoricalSyncPatterns}.";
        }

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
