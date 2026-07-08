using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Resilience;

namespace TrueCommerce.Api.Application.Services;

public sealed class EventsTriageService(
    OperationalCatalog catalog,
    IErrorClassifier classifier,
    IResolutionAgentProvider provider,
    TrueCommerceDbContext dbContext,
    RetryPolicy retryPolicy,
    PersistenceFailureHandler persistenceHandler) : IEventsTriageService
{
    public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        var partner = catalog.FindPartner(request.PartnerId)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the local catalog.");

        var response = await provider.TriageAsync(request, cancellationToken);

        var partnerTier = Enum.TryParse<PartnerTier>(partner.PartnerTier, ignoreCase: true, out var parsedTier)
            ? parsedTier
            : PartnerTier.Tier3;

        var classification = Enum.TryParse<ErrorCategory>(response.Classification, ignoreCase: true, out var category)
            ? category
            : ErrorCategory.Unknown;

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
                ErrorCategory = response.Classification,
                Severity = response.Severity,
                RemediationHint = response.Remediation,
                FallbackUsed = response.AiStatus == "Fallback",
                ModelName = response.ModelName,
                ModelVersion = response.ModelVersion,
                Confidence = response.Confidence,
                Summary = classifier.Describe(classification),
                EvidenceJson = System.Text.Json.JsonSerializer.Serialize(request.Events),
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });

            // Attempt to persist the triage result with retry logic and graceful failure handling
            await persistenceHandler.TryExecuteAsync(
                async () => await retryPolicy.ExecuteAsync(
                    () => dbContext.SaveChangesAsync(cancellationToken),
                    "SaveTriagedEvent",
                    cancellationToken),
                "SaveTriagedEvent",
                "TriagedEvent");
        }

        return response;
    }
}
