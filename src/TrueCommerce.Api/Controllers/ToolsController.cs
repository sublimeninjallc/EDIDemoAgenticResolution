using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Controllers;

[ApiController]
[Route("tools")]
public sealed class ToolsController(
    TrueCommerceDbContext dbContext,
    SystemLogStream logStream) : ControllerBase
{

    [HttpPost("check-partner-health")]
    public async Task<ActionResult<ToolResponse>> CheckPartnerHealth(
        [FromBody] CheckPartnerHealthRequest request,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /tools/check-partner-health", $"Partner: {request.PartnerId}");

        try
        {
            var partner = await dbContext.Partners
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken);

            if (partner is null)
            {
                return Ok(new ToolResponse
                {
                    ToolName = "check_partner_health",
                    Status = "escalate",
                    Message = $"Partner {request.PartnerId} not found in database"
                });
            }

            var daysInactive = (DateTimeOffset.UtcNow - partner.UpdatedAtUtc).TotalDays;
            var healthScore = partner.IsActive ? 100 : 0;
            if (daysInactive > 7) healthScore = Math.Max(0, 100 - (int)daysInactive);

            return Ok(new ToolResponse
            {
                ToolName = "check_partner_health",
                Status = partner.IsActive ? "success" : "escalate",
                Data = new
                {
                    partner.Id,
                    partner.PartnerName,
                    partner.PartnerTier,
                    is_active = partner.IsActive,
                    last_sync = partner.UpdatedAtUtc,
                    health_score = healthScore
                },
                Message = partner.IsActive
                    ? $"{partner.PartnerName} is operational"
                    : $"{partner.PartnerName} is inactive"
            });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /tools/check-partner-health", ex.Message);
            return Ok(new ToolResponse
            {
                ToolName = "check_partner_health",
                Status = "escalate",
                Message = $"Tool error: {ex.Message}"
            });
        }
    }

    [HttpPost("check-sync-history")]
    public async Task<ActionResult<ToolResponse>> CheckSyncHistory(
        [FromBody] CheckSyncHistoryRequest request,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /tools/check-sync-history", $"Partner: {request.PartnerId}");

        try
        {
            var partner = await dbContext.Partners
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken);

            if (partner is null)
            {
                return Ok(new ToolResponse
                {
                    ToolName = "check_sync_history",
                    Status = "escalate",
                    Message = "Partner not found"
                });
            }

            var recentEvents = await dbContext.CanonicalEvents
                .AsNoTracking()
                .Where(e => e.PartnerId == request.PartnerId)
                .OrderByDescending(e => e.NormalizedAtUtc)
                .Take(10)
                .ToListAsync(cancellationToken);

            var successCount = recentEvents.Count;
            var successRate = recentEvents.Count > 0 ? 1.0m : 0m;

            return Ok(new ToolResponse
            {
                ToolName = "check_sync_history",
                Status = successRate >= 0.8m ? "success" : "escalate",
                Data = new
                {
                    partner.PartnerName,
                    expected_cadence = request.ExpectedCadence,
                    last_sync = partner.UpdatedAtUtc,
                    recent_events_count = recentEvents.Count,
                    success_rate = successRate,
                    correlation_id = request.CorrelationId
                },
                Message = $"Sync history for {partner.PartnerName}: {successRate:P} success rate"
            });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /tools/check-sync-history", ex.Message);
            return Ok(new ToolResponse
            {
                ToolName = "check_sync_history",
                Status = "escalate",
                Message = $"Tool error: {ex.Message}"
            });
        }
    }

    [HttpPost("open-internal-ticket")]
    public async Task<ActionResult<ToolResponse>> OpenInternalTicket(
        [FromBody] OpenInternalTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /tools/open-internal-ticket", $"Anomaly: {request.AnomalyId}");

        try
        {
            var ticketId = $"INC-{request.AnomalyId.ToString("N")[..8].ToUpperInvariant()}";

            return Ok(new ToolResponse
            {
                ToolName = "open_internal_ticket",
                Status = "success",
                Data = new
                {
                    ticket_id = ticketId,
                    anomaly_id = request.AnomalyId,
                    partner_id = request.PartnerId,
                    created_at = DateTimeOffset.UtcNow,
                    severity = request.Severity
                },
                Message = $"Ticket {ticketId} opened for {request.PartnerName}"
            });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /tools/open-internal-ticket", ex.Message);
            return Ok(new ToolResponse
            {
                ToolName = "open_internal_ticket",
                Status = "escalate",
                Message = $"Tool error: {ex.Message}"
            });
        }
    }

    [HttpPost("notify-partner-outreach")]
    public async Task<ActionResult<ToolResponse>> NotifyPartnerOutreach(
        [FromBody] NotifyPartnerOutreachRequest request,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /tools/notify-partner-outreach", $"Partner: {request.PartnerName}");

        try
        {
            logStream.Append("Information", "OUTREACH", $"Partner: {request.PartnerName}, Issue: {request.IssueSummary}");

            return Ok(new ToolResponse
            {
                ToolName = "notify_partner_outreach",
                Status = "success",
                Data = new
                {
                    partner_name = request.PartnerName,
                    notification_queued = true,
                    queued_at = DateTimeOffset.UtcNow
                },
                Message = $"Outreach notification queued for {request.PartnerName}"
            });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /tools/notify-partner-outreach", ex.Message);
            return Ok(new ToolResponse
            {
                ToolName = "notify_partner_outreach",
                Status = "escalate",
                Message = $"Tool error: {ex.Message}"
            });
        }
    }

    [HttpPost("escalate-to-operations")]
    public async Task<ActionResult<ToolResponse>> EscalateToOperations(
        [FromBody] EscalateToOperationsRequest request,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /tools/escalate-to-operations", $"Anomaly: {request.AnomalyId}");

        try
        {
            var anomaly = await dbContext.Anomalies
                .FirstOrDefaultAsync(a => a.Id == request.AnomalyId, cancellationToken);

            if (anomaly is not null)
            {
                anomaly.Status = "Escalated";
                anomaly.UpdatedAtUtc = DateTimeOffset.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            return Ok(new ToolResponse
            {
                ToolName = "escalate_to_operations",
                Status = "success",
                Data = new
                {
                    anomaly_id = request.AnomalyId,
                    escalation_reason = request.Reason,
                    severity = request.Severity,
                    escalated_at = DateTimeOffset.UtcNow
                },
                Message = $"Escalation recorded for severity {request.Severity}: {request.Reason}"
            });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /tools/escalate-to-operations", ex.Message);
            return Ok(new ToolResponse
            {
                ToolName = "escalate_to_operations",
                Status = "escalate",
                Message = $"Tool error: {ex.Message}"
            });
        }
    }
}

public sealed class CheckPartnerHealthRequest
{
    public Guid PartnerId { get; set; }
    public string PartnerName { get; set; } = string.Empty;
    public string PartnerTier { get; set; } = string.Empty;
}

public sealed class CheckSyncHistoryRequest
{
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string ExpectedCadence { get; set; } = string.Empty;
}

public sealed class OpenInternalTicketRequest
{
    public Guid AnomalyId { get; set; }
    public Guid PartnerId { get; set; }
    public string PartnerName { get; set; } = string.Empty;
    public int Severity { get; set; }
}

public sealed class NotifyPartnerOutreachRequest
{
    public string PartnerName { get; set; } = string.Empty;
    public string IssueSummary { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
}

public sealed class EscalateToOperationsRequest
{
    public Guid AnomalyId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int Severity { get; set; }
}

public sealed class ToolResponse
{
    public string ToolName { get; set; } = string.Empty;
    public string Status { get; set; } = "success";
    public object? Data { get; set; }
    public string Message { get; set; } = string.Empty;
}
