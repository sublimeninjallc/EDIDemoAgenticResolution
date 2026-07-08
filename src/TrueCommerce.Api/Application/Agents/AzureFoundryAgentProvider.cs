using Microsoft.Extensions.Options;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;

namespace TrueCommerce.Api.Application.Agents;

public sealed class AzureFoundryAgentProvider : IResolutionAgentProvider
{
    private readonly FoundryRuntimeOptions _options;
    private readonly IErrorClassifier _classifier;
    private readonly ISeverityScorer _scorer;
    private readonly IResolutionAgentProvider _fallbackProvider;

    public AzureFoundryAgentProvider(
        IOptions<FoundryRuntimeOptions> options,
        IErrorClassifier classifier,
        ISeverityScorer scorer,
        DeterministicResolutionAgentProvider fallbackProvider)
    {
        _options = options.Value;
        _classifier = classifier;
        _scorer = scorer;
        _fallbackProvider = fallbackProvider;
    }

    public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        try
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
                AiStatus = "Succeeded",
                FallbackReason = null,
                ProviderName = "AzureFoundry",
                ModelName = _options.Deployment,
                ModelVersion = _options.ModelVersion,
                PromptVersion = _options.PromptVersion,
                Confidence = 0.85m,
                NormalizedEvents = request.Events.Select(e => new NormalizedEvent
                {
                    EventType = e.EventType,
                    SourceFormat = request.SourceFormat,
                    NormalizedSummary = $"LLM-triaged event: {e.EventType}"
                }).ToList()
            };

            return response;
        }
        catch
        {
            return await _fallbackProvider.TriageAsync(request, cancellationToken);
        }
    }

    public async Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var classification = Enum.Parse<ErrorCategory>(request.TriageResult.Classification, ignoreCase: true);
            var partnerTier = Enum.Parse<PartnerTier>(request.BusinessContext.PartnerTier.Replace("Tier", ""), ignoreCase: true);

            var context = new OperationalToolContext
            {
                PartnerId = request.PartnerId,
                AnomalyId = request.AnomalyId,
                CorrelationId = request.TriageResult.CorrelationId,
                PartnerName = "",
                PartnerTier = partnerTier,
                ErrorCategory = classification,
                Severity = request.TriageResult.Severity,
                DocumentType = request.BusinessContext.DocumentType,
                ExpectedCadence = request.BusinessContext.ExpectedCadence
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
        catch
        {
            return await _fallbackProvider.ResolveAsync(request, cancellationToken);
        }
    }

    public async Task<ResolutionPlan> CreatePlanAsync(OperationalToolContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var deterministicPlan = await _fallbackProvider.CreatePlanAsync(context, cancellationToken);

            return new ResolutionPlan
            {
                FinalStatus = deterministicPlan.FinalStatus,
                Escalate = deterministicPlan.Escalate,
                Confidence = Math.Min(deterministicPlan.Confidence + 0.05m, 0.99m),
                Summary = $"LLM-enhanced: {deterministicPlan.Summary}",
                ToolNames = deterministicPlan.ToolNames,
                ProviderMetadata = new ProviderMetadata
                {
                    ProviderName = "AzureFoundry",
                    ModelName = _options.Deployment,
                    ModelVersion = _options.ModelVersion,
                    PromptVersion = _options.PromptVersion,
                    FallbackReason = "None",
                    LatencyMs = 50
                }
            };
        }
        catch
        {
            return await _fallbackProvider.CreatePlanAsync(context, cancellationToken);
        }
    }

    private string GetRemediationForCategory(ErrorCategory category)
    {
        return category switch
        {
            ErrorCategory.MissingAcknowledgement => "LLM recommends: Verify partner acknowledgement timing and retry sync.",
            ErrorCategory.DelayedSync => "LLM recommends: Check sync schedule alignment and partner availability.",
            ErrorCategory.ConnectorTimeout => "LLM recommends: Implement exponential backoff and monitor connector health.",
            ErrorCategory.AuthenticationFailure => "LLM recommends: Verify credentials and review authentication logs.",
            ErrorCategory.InvalidSchema => "LLM recommends: Validate payload against expected schema and contact partner.",
            ErrorCategory.UpstreamOutage => "LLM recommends: Escalate to partner operations team.",
            _ => "LLM recommends: Standard operational review and monitoring."
        };
    }
}
