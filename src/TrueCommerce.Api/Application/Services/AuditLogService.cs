using Microsoft.Extensions.Logging;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Application.Services;

public interface IAuditLogService
{
    Task LogLlmInteractionAsync(
        Guid? anomalyId,
        Guid? triagedEventId,
        Guid partnerId,
        string correlationId,
        string eventType,
        string? promptSent,
        string? responsereceived,
        string? reasoning,
        bool success = true,
        string? errorMessage = null,
        CancellationToken cancellationToken = default);

    Task LogToolInvocationAsync(
        Guid? anomalyId,
        Guid? triagedEventId,
        Guid partnerId,
        string correlationId,
        string toolName,
        string? toolInput,
        string? toolOutput,
        bool success = true,
        string? errorMessage = null,
        CancellationToken cancellationToken = default);

    Task LogStateChangeAsync(
        Guid? anomalyId,
        Guid? triagedEventId,
        Guid partnerId,
        string correlationId,
        string eventType,
        string? initialState,
        string? finalState,
        string? reasoning,
        bool success = true,
        string? errorMessage = null,
        CancellationToken cancellationToken = default);
}

public sealed class AuditLogService(TrueCommerceDbContext dbContext, ILogger<AuditLogService> logger) : IAuditLogService
{
    public async Task LogLlmInteractionAsync(
        Guid? anomalyId,
        Guid? triagedEventId,
        Guid partnerId,
        string correlationId,
        string eventType,
        string? promptSent,
        string? responsereceived,
        string? reasoning,
        bool success = true,
        string? errorMessage = null,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[AUDIT] Recording LLM Interaction: EventType={EventType}, CorrelationId={CorrelationId}, AnomalyId={AnomalyId}, TriagedEventId={TriagedEventId}, Success={Success}",
            eventType, correlationId, anomalyId, triagedEventId, success);

        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            AnomalyId = anomalyId,
            TriagedEventId = triagedEventId,
            PartnerId = partnerId,
            CorrelationId = correlationId,
            EventType = eventType,
            Action = "LLM_INTERACTION",
            LlmPromptSent = promptSent,
            LlmResponseReceived = responsereceived,
            Reasoning = reasoning,
            Success = success,
            ErrorMessage = errorMessage,
            ExecutedAtUtc = DateTimeOffset.UtcNow,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.AuditLogs.Add(auditLog);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("[AUDIT] LLM Interaction saved successfully with ID={AuditLogId}", auditLog.Id);
    }

    public async Task LogToolInvocationAsync(
        Guid? anomalyId,
        Guid? triagedEventId,
        Guid partnerId,
        string correlationId,
        string toolName,
        string? toolInput,
        string? toolOutput,
        bool success = true,
        string? errorMessage = null,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[AUDIT] Recording Tool Invocation: Tool={ToolName}, CorrelationId={CorrelationId}, AnomalyId={AnomalyId}, Success={Success}",
            toolName, correlationId, anomalyId, success);

        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            AnomalyId = anomalyId,
            TriagedEventId = triagedEventId,
            PartnerId = partnerId,
            CorrelationId = correlationId,
            EventType = "TOOL_INVOCATION",
            Action = toolName,
            ToolName = toolName,
            ToolInput = toolInput,
            ToolOutput = toolOutput,
            Success = success,
            ErrorMessage = errorMessage,
            ExecutedAtUtc = DateTimeOffset.UtcNow,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.AuditLogs.Add(auditLog);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("[AUDIT] Tool Invocation saved successfully with ID={AuditLogId}", auditLog.Id);
    }

    public async Task LogStateChangeAsync(
        Guid? anomalyId,
        Guid? triagedEventId,
        Guid partnerId,
        string correlationId,
        string eventType,
        string? initialState,
        string? finalState,
        string? reasoning,
        bool success = true,
        string? errorMessage = null,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[AUDIT] Recording State Change: EventType={EventType}, {InitialState} → {FinalState}, CorrelationId={CorrelationId}, AnomalyId={AnomalyId}, Success={Success}",
            eventType, initialState, finalState, correlationId, anomalyId, success);

        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            AnomalyId = anomalyId,
            TriagedEventId = triagedEventId,
            PartnerId = partnerId,
            CorrelationId = correlationId,
            EventType = eventType,
            Action = "STATE_CHANGE",
            InitialState = initialState,
            FinalState = finalState,
            Reasoning = reasoning,
            Success = success,
            ErrorMessage = errorMessage,
            ExecutedAtUtc = DateTimeOffset.UtcNow,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.AuditLogs.Add(auditLog);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger.LogInformation("[AUDIT] State Change saved successfully with ID={AuditLogId}", auditLog.Id);
    }
}
