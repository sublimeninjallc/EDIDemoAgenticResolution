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
    PersistenceFailureHandler persistenceHandler,
    IAuditLogService auditLogService) : IEventsTriageService
{
    public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        // Load partner from database
        var partner = await dbContext.Partners
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the database.");

        // Log triage interaction
        var promptJson = System.Text.Json.JsonSerializer.Serialize(new { request.CorrelationId, request.SourceSystem, request.SourceFormat, EventCount = request.Events.Count });

        // Get triage response from provider (LLM or deterministic fallback)
        var response = await provider.TriageAsync(request, cancellationToken);

        // Log LLM response
        var responseJson = System.Text.Json.JsonSerializer.Serialize(new { response.Classification, response.Severity, response.Confidence, response.AiStatus });
        await auditLogService.LogLlmInteractionAsync(
            anomalyId: null,
            triagedEventId: null,
            partnerId: partner.Id,
            correlationId: request.CorrelationId,
            eventType: "TRIAGE_CLASSIFICATION",
            promptSent: promptJson,
            responsereceived: responseJson,
            reasoning: $"LLM classified as {response.Classification} with severity {response.Severity}/10, confidence {response.Confidence:P}",
            success: !response.FallbackReason?.Contains("failed", System.StringComparison.OrdinalIgnoreCase) ?? true,
            errorMessage: response.FallbackReason,
            cancellationToken: cancellationToken);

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
            CanonicalEventId = canonicalEvent?.Id ?? Guid.Empty,
            PartnerId = partner.Id,
            CorrelationId = request.CorrelationId,
            ErrorCategory = response.Classification,
            Severity = response.Severity,
            RemediationHint = response.Remediation,
            FallbackUsed = response.AiStatus == "Fallback",
            ModelName = response.ModelName,
            ModelVersion = response.ModelVersion,
            PromptVersion = response.PromptVersion,
            Confidence = response.Confidence,
            Summary = response.Classification,
            EvidenceJson = System.Text.Json.JsonSerializer.Serialize(request.Events),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.TriagedEvents.Add(triagedEvent);

        // Log state change to Triaged
        await auditLogService.LogStateChangeAsync(
            anomalyId: null,
            triagedEventId: triageId,
            partnerId: partner.Id,
            correlationId: request.CorrelationId,
            eventType: "TRIAGE_STATE_CHANGE",
            initialState: "Pending",
            finalState: "Triaged",
            reasoning: $"Event triaged as {response.Classification}",
            success: true,
            cancellationToken: cancellationToken);

        // Create Anomaly record if severity indicates actionable issue (threshold: >= 1 for demo/testing)
        var anomalyId = Guid.NewGuid();
        if (response.Severity >= 1)
        {
            // Ensure CorrelationId is never empty (prevent unique constraint violations)
            var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
                ? Guid.NewGuid().ToString()
                : request.CorrelationId;

            var anomaly = new Anomaly
            {
                Id = anomalyId,
                PartnerId = partner.Id,
                CorrelationId = correlationId,
                Title = $"{response.Classification}: {correlationId}",
                Status = "Open",
                Severity = response.Severity,
                DetectedAtUtc = DateTimeOffset.UtcNow,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                Description = response.Remediation
            };
            dbContext.Anomalies.Add(anomaly);

            // Log anomaly creation
            await auditLogService.LogStateChangeAsync(
                anomalyId: anomalyId,
                triagedEventId: triageId,
                partnerId: partner.Id,
                correlationId: correlationId,
                eventType: "ANOMALY_CREATED",
                initialState: "None",
                finalState: $"Open (Severity {response.Severity}/10)",
                reasoning: $"Auto-created anomaly: severity {response.Severity} >= threshold of 1",
                success: true,
                cancellationToken: cancellationToken);
        }

        // ============================================================================
        // TRANSACTION MANAGEMENT: Wrap triage and anomaly creation in a transaction
        // This ensures that if TriagedEvent creation fails, the Anomaly won't be created either.
        // All changes are either committed together or rolled back together (atomicity).
        // ============================================================================
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                async () => await dbContext.ExecuteInTransactionAsync(
                    async () => await dbContext.SaveChangesAsync(cancellationToken),
                    System.Data.IsolationLevel.ReadCommitted,
                    cancellationToken),
                "SaveTriagedEventWithTransaction",
                cancellationToken),
            "SaveTriagedEventWithTransaction",
            "TriagedEvent");

        // Add triaged event ID and anomaly ID to response
        response.Id = triageId;
        // Store anomaly ID in response as extension property
        response.AnomalyId = response.Severity >= 3 ? anomalyId : null;

        return response;
    }
}
