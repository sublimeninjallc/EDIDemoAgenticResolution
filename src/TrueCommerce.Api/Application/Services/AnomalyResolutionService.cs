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
    PersistenceFailureHandler persistenceHandler) : IAnomalyResolutionService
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
            await dbContext.SaveChangesAsync(cancellationToken);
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

        var plan = await agentProvider.CreatePlanAsync(toolContext, cancellationToken).ConfigureAwait(false);

        var toolResults = new List<OperationalToolResult>(plan.ToolNames.Count);
        foreach (var toolName in plan.ToolNames)
        {
            toolResults.Add(await toolRegistry.ExecuteAsync(toolName, toolContext, cancellationToken).ConfigureAwait(false));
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

        var anomalyRecord = dbContext.Anomalies.FirstOrDefault(item => item.Id == anomaly.Id);
        if (anomalyRecord is not null)
        {
            anomalyRecord.CurrentResolutionTraceId = traceId;
            anomalyRecord.Status = plan.Escalate ? "Escalated" : "Resolved";
            anomalyRecord.UpdatedAtUtc = completedAtUtc;
        }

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
