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
    IResolutionAgentProvider provider,
    TrueCommerceDbContext dbContext,
    RetryPolicy retryPolicy,
    PersistenceFailureHandler persistenceHandler) : IEventsTriageService
{
    public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        // Load partner from database
        var partner = await dbContext.Partners
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the database.");

        // Get triage response from provider (LLM or deterministic fallback)
        var response = await provider.TriageAsync(request, cancellationToken);

        // Parse classification to enum
        var classification = Enum.TryParse<ErrorCategory>(response.Classification, ignoreCase: true, out var category)
            ? category
            : ErrorCategory.Unknown;

        // Find corresponding canonical event
        var canonicalEvent = await dbContext.CanonicalEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.PartnerId == partner.Id && item.CorrelationId == request.CorrelationId, cancellationToken);

        // Create TriagedEvent record
        var triageId = Guid.NewGuid();
        var triagedEvent = new TriagedEvent
        {
            Id = triageId,
            CanonicalEventId = canonicalEvent?.Id ?? Guid.NewGuid(),
            PartnerId = partner.Id,
            CorrelationId = request.CorrelationId,
            ErrorCategory = response.Classification,
            Severity = response.Severity,
            RemediationHint = response.Remediation,
            FallbackUsed = response.AiStatus == "Fallback",
            ModelName = response.ModelName,
            ModelVersion = response.ModelVersion,
            Confidence = response.Confidence,
            Summary = response.Classification,
            EvidenceJson = System.Text.Json.JsonSerializer.Serialize(request.Events),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.TriagedEvents.Add(triagedEvent);

        // Create Anomaly record if severity is high enough (threshold: >= 5)
        var anomalyId = Guid.NewGuid();
        if (response.Severity >= 5)
        {
            var anomaly = new Anomaly
            {
                Id = anomalyId,
                PartnerId = partner.Id,
                Title = $"{response.Classification}: {request.CorrelationId}",
                Status = "Open",
                Severity = response.Severity,
                DetectedAtUtc = DateTimeOffset.UtcNow,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            dbContext.Anomalies.Add(anomaly);
        }

        // Attempt to persist with retry logic
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                () => dbContext.SaveChangesAsync(cancellationToken),
                "SaveTriagedEvent",
                cancellationToken),
            "SaveTriagedEvent",
            "TriagedEvent");

        // Add triaged event ID and anomaly ID to response
        response.Id = triageId;
        // Store anomaly ID in response as extension property
        response.AnomalyId = response.Severity >= 5 ? anomalyId : null;

        return response;
    }
}
