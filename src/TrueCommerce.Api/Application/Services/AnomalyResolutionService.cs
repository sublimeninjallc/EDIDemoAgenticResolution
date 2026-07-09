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
        // Load anomaly from database, or create if doesn't exist
        var anomaly = await dbContext.Anomalies
            .FirstOrDefaultAsync(a => a.Id == request.AnomalyId, cancellationToken);

        if (anomaly == null)
        {
            // Auto-create anomaly if it doesn't exist (handles direct resolution requests)
            anomaly = new Anomaly
            {
                Id = request.AnomalyId,
                PartnerId = request.PartnerId,
                Title = $"{request.TriageResult.Classification}: Auto-created for resolution",
                Status = "Open",
                Severity = request.TriageResult.Severity,
                DetectedAtUtc = DateTimeOffset.UtcNow,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            dbContext.Anomalies.Add(anomaly);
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
            ExpectedCadence = request.BusinessContext.ExpectedCadence
        };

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
        foreach (var toolName in plan.ToolNames)
        {
            var toolResult = await toolRegistry.ExecuteAsync(toolName, toolContext, cancellationToken).ConfigureAwait(false);
            toolResults.Add(toolResult);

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
        var startedAtUtc = DateTimeOffset.UtcNow;
        var completedAtUtc = startedAtUtc.AddSeconds(Math.Max(toolResults.Count, 1));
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
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            CreatedAtUtc = completedAtUtc,
            UpdatedAtUtc = completedAtUtc
        };

        dbContext.ResolutionTraces.Add(trace);

        for (var index = 0; index < toolResults.Count; index++)
        {
            var toolResult = toolResults[index];
            var toolStartedAtUtc = startedAtUtc.AddSeconds(index);
            var toolCompletedAtUtc = toolStartedAtUtc.AddSeconds(1);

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
        anomaly.Status = newStatus;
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

        // Attempt to persist resolution data with retry logic and graceful failure handling
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                () => dbContext.SaveChangesAsync(cancellationToken),
                "SaveResolutionTrace",
                cancellationToken),
            "SaveResolutionTrace",
            "ResolutionTrace");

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
            FallbackReason = plan.ProviderMetadata.FallbackReason
        };
    }
}
