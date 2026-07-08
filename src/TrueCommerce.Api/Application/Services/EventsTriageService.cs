using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Application.Services;

public sealed class EventsTriageService(
    OperationalCatalog catalog,
    IErrorClassifier classifier,
    ISeverityScorer scorer,
    TrueCommerceDbContext dbContext) : IEventsTriageService
{
    public Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        var partner = catalog.FindPartner(request.PartnerId)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the local catalog.");

        var partnerTier = Enum.TryParse<PartnerTier>(partner.PartnerTier, ignoreCase: true, out var parsedTier)
            ? parsedTier
            : PartnerTier.Tier3;

        var classification = classifier.Classify(request);
        var businessContext = new BusinessContext
        {
            PartnerTier = partner.PartnerTier,
            DocumentType = request.SourceFormat,
            ExpectedCadence = partner.ExpectedCadence
        };

        var severity = scorer.Score(classification, partnerTier, request.Events, businessContext);
        var confidence = scorer.Confidence(classification, partnerTier, severity, request.Events.Count);

        var canonicalEvent = dbContext.CanonicalEvents
            .AsNoTracking()
            .FirstOrDefault(item => item.PartnerId == partner.Id && item.CorrelationId == request.CorrelationId);

        if (canonicalEvent is not null)
        {
            dbContext.TriagedEvents.Add(new TriagedEvent
            {
                Id = Guid.NewGuid(),
                CanonicalEventId = canonicalEvent.Id,
                PartnerId = partner.Id,
                CorrelationId = request.CorrelationId,
                ErrorCategory = classification.ToString(),
                Severity = severity,
                RemediationHint = classifier.GetRemediation(classification),
                FallbackUsed = classification == ErrorCategory.Unknown,
                ModelName = "rules-engine",
                ModelVersion = "rules-v1",
                Confidence = confidence,
                Summary = classifier.Describe(classification),
                EvidenceJson = System.Text.Json.JsonSerializer.Serialize(request.Events),
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });

            dbContext.SaveChanges();
        }

        var response = new EventsTriageResponse
        {
            PartnerId = request.PartnerId,
            CorrelationId = request.CorrelationId,
            Classification = classification.ToString(),
            Severity = severity,
            Remediation = classifier.GetRemediation(classification),
            AiStatus = "Deterministic",
            FallbackReason = classification == ErrorCategory.Unknown
                ? classifier.GetFallbackReason(classification)
                : null,
            ProviderName = "DeterministicRules",
            ModelName = "rules-engine",
            ModelVersion = "rules-v1",
            PromptVersion = "triage-v1",
            Confidence = confidence,
            NormalizedEvents = request.Events.Select(item => new NormalizedEvent
            {
                EventType = item.EventType,
                SourceFormat = request.SourceFormat,
                NormalizedSummary = $"{item.EventType} observed for {request.CorrelationId} from {request.SourceSystem}."
            }).ToList()
        };

        return Task.FromResult(response);
    }
}
