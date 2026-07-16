using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Tools;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Resilience;

namespace TrueCommerce.Api.Application.Services;

public sealed class AnomalyResolutionService(
    IResolutionAgentProvider agentProvider,
    IOperationalToolRegistry toolRegistry,
    TrueCommerceDbContext dbContext,
    RetryPolicy retryPolicy,
    PersistenceFailureHandler persistenceHandler,
    IAuditLogService auditLogService) : IAnomalyResolutionService
{
    public async Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default)
    {
        // Load anomaly from database, or create if doesn't exist using INSERT-IF-NOT-EXISTS pattern
        var anomaly = await GetOrCreateAnomalyAsync(request, cancellationToken);
        if (anomaly == null)
        {
            throw new InvalidOperationException($"Failed to retrieve or create anomaly '{request.AnomalyId}' for partner '{request.PartnerId}'.");
        }

        // Load partner from database
        var partner = await dbContext.Partners
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the database.");

        var partnerTier = Enum.TryParse<PartnerTier>(request.BusinessContext.PartnerTier, ignoreCase: true, out var parsedTier)
            ? parsedTier
            : Enum.TryParse<PartnerTier>(partner.PartnerTier, ignoreCase: true, out parsedTier)
                ? parsedTier
                : PartnerTier.Tier3;

        // Contextual metadata from the alert; derived from the partner record when the caller omits it
        var historicalSyncPatterns = !string.IsNullOrWhiteSpace(request.BusinessContext.HistoricalSyncPatterns)
            ? request.BusinessContext.HistoricalSyncPatterns
            : $"Expected cadence: {(string.IsNullOrWhiteSpace(request.BusinessContext.ExpectedCadence) ? "unknown" : request.BusinessContext.ExpectedCadence)}; last recorded activity {partner.UpdatedAtUtc:yyyy-MM-dd HH:mm} UTC";
        var lastKnownStatus = !string.IsNullOrWhiteSpace(request.BusinessContext.LastKnownStatus)
            ? request.BusinessContext.LastKnownStatus
            : (partner.IsActive ? "Active" : "Inactive");

        var toolContext = new OperationalToolContext
        {
            PartnerId = partner.Id,
            AnomalyId = anomaly.Id,
            CorrelationId = request.TriageResult.CorrelationId,
            PartnerName = partner.PartnerName,
            PartnerTier = partnerTier,
            ErrorCategory = Enum.TryParse<ErrorCategory>(request.TriageResult.Classification, ignoreCase: true, out var parsedCategory)
                ? parsedCategory
                : ErrorCategory.Unknown,
            Severity = request.TriageResult.Severity,
            DocumentType = request.BusinessContext.DocumentType,
            ExpectedCadence = request.BusinessContext.ExpectedCadence,
            HistoricalSyncPatterns = historicalSyncPatterns,
            LastKnownStatus = lastKnownStatus
        };

        var startedAtUtc = DateTimeOffset.UtcNow;

        // Log resolution planning
        var planPromptJson = System.Text.Json.JsonSerializer.Serialize(new { anomaly.Title, partner.PartnerName, toolContext.PartnerTier, toolContext.Severity });
        var plan = await agentProvider.CreatePlanAsync(toolContext, cancellationToken).ConfigureAwait(false);
        var planResponseJson = System.Text.Json.JsonSerializer.Serialize(new { plan.ToolNames, plan.Summary, plan.FinalStatus, plan.Escalate });

        await auditLogService.LogLlmInteractionAsync(
            anomalyId: anomaly.Id,
            triagedEventId: null,
            partnerId: partner.Id,
            correlationId: request.TriageResult.CorrelationId,
            eventType: "RESOLUTION_PLANNING",
            promptSent: planPromptJson,
            responsereceived: planResponseJson,
            reasoning: plan.Summary,
            success: true,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        var toolResults = new List<OperationalToolResult>(plan.ToolNames.Count);
        var toolTimings = new List<(DateTimeOffset StartedAtUtc, DateTimeOffset CompletedAtUtc)>(plan.ToolNames.Count);
        foreach (var toolName in plan.ToolNames)
        {
            var toolStartedAtUtc = DateTimeOffset.UtcNow;
            var toolResult = await toolRegistry.ExecuteAsync(toolName, toolContext, cancellationToken).ConfigureAwait(false);
            toolResults.Add(toolResult);
            toolTimings.Add((toolStartedAtUtc, DateTimeOffset.UtcNow));

            // Log tool invocation
            await auditLogService.LogToolInvocationAsync(
                anomalyId: anomaly.Id,
                triagedEventId: null,
                partnerId: partner.Id,
                correlationId: request.TriageResult.CorrelationId,
                toolName: toolName,
                toolInput: System.Text.Json.JsonSerializer.Serialize(new { toolContext.PartnerId, toolContext.AnomalyId, toolContext.PartnerName }),
                toolOutput: toolResult.Summary,
                success: toolResult.Status == ToolStatus.Succeeded,
                errorMessage: toolResult.Status == ToolStatus.Succeeded ? null : $"Tool failed: {toolResult.Summary}",
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        var actionsTaken = toolResults.Select(result => result.Summary).ToList();
        var toolsInvoked = toolResults.Select(result => result.ToolName).ToList();
        var completedAtUtc = DateTimeOffset.UtcNow;
        var traceId = Guid.NewGuid();

        var trace = new ResolutionTrace
        {
            Id = traceId,
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            ResolutionState = plan.FinalStatus.ToString(),
            RecommendedAction = actionsTaken.FirstOrDefault() ?? plan.Summary,
            EscalationDecision = plan.Escalate ? "Human review required" : "Automated resolution accepted",
            Confidence = plan.Confidence,
            TraceSummary = plan.Summary,
            ModelName = plan.ProviderMetadata.ModelName,
            ModelVersion = plan.ProviderMetadata.ModelVersion,
            PromptVersion = plan.ProviderMetadata.PromptVersion,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            CreatedAtUtc = completedAtUtc,
            UpdatedAtUtc = completedAtUtc
        };

        dbContext.ResolutionTraces.Add(trace);

        for (var index = 0; index < toolResults.Count; index++)
        {
            var toolResult = toolResults[index];
            var (toolStartedAtUtc, toolCompletedAtUtc) = toolTimings[index];

            dbContext.ToolCallRecords.Add(new ToolCallRecord
            {
                Id = Guid.NewGuid(),
                ResolutionTraceId = traceId,
                ToolName = toolResult.ToolName,
                ToolAction = "Execute",
                RequestJson = System.Text.Json.JsonSerializer.Serialize(toolContext),
                ResponseJson = System.Text.Json.JsonSerializer.Serialize(toolResult),
                Succeeded = toolResult.Status == ToolStatus.Succeeded,
                StartedAtUtc = toolStartedAtUtc,
                CompletedAtUtc = toolCompletedAtUtc,
                CreatedAtUtc = toolCompletedAtUtc,
                UpdatedAtUtc = toolCompletedAtUtc
            });
        }

        // Reuse tracked instance from dbContext instead of re-fetching
        anomaly.CurrentResolutionTraceId = traceId;
        var newStatus = plan.Escalate ? "Escalated" : "Resolved";
        anomaly.ResolutionStatus = newStatus;
        anomaly.ResolutionOutcome = plan.FinalStatus.ToString();
        anomaly.ResolvedAtUtc = completedAtUtc;
        anomaly.UpdatedAtUtc = completedAtUtc;

        // Log resolution state change
        await auditLogService.LogStateChangeAsync(
            anomalyId: anomaly.Id,
            triagedEventId: null,
            partnerId: partner.Id,
            correlationId: request.TriageResult.CorrelationId,
            eventType: "RESOLUTION_STATE_CHANGE",
            initialState: "Open",
            finalState: newStatus,
            reasoning: $"{plan.Summary}. Confidence: {plan.Confidence:P}. Escalation: {(plan.Escalate ? "Required" : "Not required")}",
            success: true,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        // ============================================================================
        // TRANSACTION MANAGEMENT: Wrap all database changes in an explicit transaction
        // This ensures that ResolutionTrace, ToolCallRecords, and Anomaly updates are
        // all saved atomically, or all rolled back if any single operation fails.
        // ============================================================================
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                async () => await dbContext.ExecuteInTransactionAsync(
                    async () => await dbContext.SaveChangesAsync(cancellationToken),
                    System.Data.IsolationLevel.ReadCommitted,
                    cancellationToken),
                "SaveResolutionTraceWithTransaction",
                cancellationToken),
            "SaveResolutionTraceWithTransaction",
            "ResolutionTrace");

        var toolCalls = toolResults.Select((toolResult, index) => new AgentToolCall
        {
            ToolName = toolResult.ToolName,
            Status = toolResult.Status.ToString(),
            Parameters = new Dictionary<string, object>
            {
                ["partnerId"] = toolContext.PartnerId,
                ["anomalyId"] = toolContext.AnomalyId,
                ["partnerName"] = toolContext.PartnerName,
                ["partnerTier"] = toolContext.PartnerTier.ToString()
            },
            Result = new Dictionary<string, object>
            {
                ["summary"] = toolResult.Summary,
                ["status"] = toolResult.Status.ToString()
            },
            ExecutedAtUtc = toolTimings[index].CompletedAtUtc
        }).ToList();

        return new AnomalyResolutionResponse
        {
            TraceId = traceId,
            FinalStatus = plan.FinalStatus.ToString(),
            ActionsTaken = actionsTaken,
            ToolsInvoked = toolsInvoked,
            ReasoningSummary = plan.Summary,
            EscalationFlag = plan.Escalate,
            Confidence = plan.Confidence,
            ProviderName = plan.ProviderMetadata.ProviderName,
            ModelName = plan.ProviderMetadata.ModelName,
            ModelVersion = plan.ProviderMetadata.ModelVersion,
            PromptVersion = plan.ProviderMetadata.PromptVersion,
            FallbackReason = plan.ProviderMetadata.FallbackReason,
            ToolCalls = toolCalls
        };
    }

    /// <summary>
    /// Gets or creates an anomaly using an INSERT-IF-NOT-EXISTS pattern to prevent race conditions.
    /// The unique constraint on (PartnerId, CorrelationId) ensures that concurrent requests
    /// creating the same anomaly will not cause database integrity violations.
    /// </summary>
    /// <remarks>
    /// This method handles the following scenarios:
    /// 1. Anomaly with the given ID already exists in cache -> return it
    /// 2. Anomaly with (PartnerId, CorrelationId) exists but different ID -> return existing
    /// 3. Anomaly doesn't exist -> create it (or gracefully handle duplicate key if race condition occurred)
    /// 4. Another thread created it between our check and insert -> retrieve and return the other's instance
    /// </remarks>
    private async Task<Anomaly?> GetOrCreateAnomalyAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            // First attempt: try to load anomaly by ID (most common case)
            var existing = await dbContext.Anomalies
                .FirstOrDefaultAsync(a => a.Id == request.AnomalyId, cancellationToken);

            if (existing != null)
            {
                return existing;
            }

            // Second attempt: check if anomaly exists by (PartnerId, CorrelationId) unique constraint
            // This handles the case where direct resolution requests use different IDs
            var anomalyByCorrelation = await dbContext.Anomalies
                .FirstOrDefaultAsync(a => a.PartnerId == request.PartnerId && a.CorrelationId == request.TriageResult.CorrelationId, cancellationToken);

            if (anomalyByCorrelation != null)
            {
                return anomalyByCorrelation;
            }

            // Create new anomaly - use INSERT-IF-NOT-EXISTS pattern via raw SQL to ensure atomicity
            var newAnomaly = new Anomaly
            {
                Id = request.AnomalyId,
                PartnerId = request.PartnerId,
                CorrelationId = request.TriageResult.CorrelationId,
                AnomalyType = request.TriageResult.Classification,
                Title = $"{request.TriageResult.Classification}: Auto-created for resolution",
                Status = "Open",
                Severity = request.TriageResult.Severity,
                DetectedAtUtc = DateTimeOffset.UtcNow,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };

            dbContext.Anomalies.Add(newAnomaly);

            try
            {
                // Attempt to save - will fail if duplicate key already exists
                await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return newAnomaly;
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                // Another thread/request created the anomaly with the same (PartnerId, CorrelationId)
                // Gracefully recover by retrieving the existing anomaly
                dbContext.ChangeTracker.Clear(); // Clear the failed entry
                var recoveredAnomaly = await dbContext.Anomalies
                    .FirstOrDefaultAsync(a => a.PartnerId == request.PartnerId && a.CorrelationId == request.TriageResult.CorrelationId, cancellationToken);

                return recoveredAnomaly ?? throw new InvalidOperationException(
                    $"Failed to retrieve anomaly for partner '{request.PartnerId}' with correlation '{request.TriageResult.CorrelationId}' after duplicate key error.");
            }
        }
        catch (Exception ex)
        {
            // Log the exception and re-throw
            throw new InvalidOperationException($"Error retrieving or creating anomaly '{request.AnomalyId}': {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Determines if a DbUpdateException is due to a unique constraint violation.
    /// SQL Server error code 2627 = Unique constraint violation
    /// SQL Server error code 2601 = Unique index violation
    /// </summary>
    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var sqlException = ex.InnerException as Microsoft.Data.SqlClient.SqlException;
        if (sqlException != null)
        {
            return sqlException.Errors.Cast<Microsoft.Data.SqlClient.SqlError>()
                .Any(e => e.Number == 2627 || e.Number == 2601);
        }

        // For other database providers, check message content
        return (ex.InnerException?.Message?.Contains("Unique constraint") ?? false)
            || (ex.InnerException?.Message?.Contains("UNIQUE") ?? false);
    }
}
