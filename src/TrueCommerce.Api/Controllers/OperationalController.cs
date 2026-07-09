using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Repositories;

namespace TrueCommerce.Api.Controllers;

[ApiController]
[Route("")]
public sealed class OperationalController(
    OperationalCatalog catalog,
    IEventsTriageService triageService,
    IAnomalyResolutionService resolutionService,
    SystemLogStream logStream,
    TriagedEventRepository triageRepository,
    ResolutionTraceRepository resolutionRepository,
    ResetDataService resetDataService,
    TrueCommerceDbContext dbContext) : ControllerBase
{
    /// <summary>
    /// Returns the current partner catalog used by the operational dashboard.
    /// </summary>
    [HttpGet("operational/partners")]
    [ProducesResponseType(typeof(IReadOnlyList<PartnerProfile>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PartnerProfile>> GetPartners()
    {
        logStream.Append("Information", "GET /operational/partners", "Partner catalog requested.");
        return Ok(catalog.Partners);
    }

    /// <summary>
    /// Returns the active anomaly summaries that the dashboard surfaces.
    /// Dynamically loads from database - not hardcoded.
    /// </summary>
    [HttpGet("operational/anomalies")]
    [ProducesResponseType(typeof(IReadOnlyList<AnomalySummary>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AnomalySummary>> GetAnomalies()
    {
        logStream.Append("Information", "GET /operational/anomalies", "Anomaly catalog requested.");
        var anomalies = dbContext.Anomalies
            .Select(a => new AnomalySummary
            {
                Id = a.Id,
                PartnerId = a.PartnerId,
                Title = a.Title,
                Status = a.Status,
                Severity = a.Severity,
                DetectedAtUtc = a.DetectedAtUtc,
                Summary = a.Description
            })
            .ToList();
        return Ok(anomalies);
    }

    /// <summary>
    /// Returns all operational event records in the current working set.
    /// Dynamically loads from database - not hardcoded.
    /// Events show their status progression: Pending → Triaged
    /// </summary>
    [HttpGet("operational/events")]
    [ProducesResponseType(typeof(IReadOnlyList<OperationalEventRecord>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<OperationalEventRecord>> GetEvents()
    {
        logStream.Append("Information", "GET /operational/events", "Operational events requested.");
        var events = dbContext.RawEvents
            .Select(e => new OperationalEventRecord
            {
                Id = e.Id,
                PartnerId = e.PartnerId,
                CorrelationId = e.CorrelationId,
                SourceSystem = e.SourceSystem,
                SourceFormat = e.SourceFormat,
                EventType = e.EventType,
                ExternalReference = e.ExternalReference,
                ObservedAtUtc = e.ObservedAtUtc,
                ReceivedAtUtc = e.ReceivedAtUtc,
                RawPayload = e.PayloadJson,
                NormalizedSummary = e.EventType,
                Severity = 0,
                Classification = e.Status
            })
            .ToList();
        return Ok(events);
    }

    /// <summary>
    /// Returns a single operational event by identifier.
    /// </summary>
    [HttpGet("operational/events/{eventId:guid}")]
    [ProducesResponseType(typeof(OperationalEventRecord), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<OperationalEventRecord> GetEvent([FromRoute] Guid eventId)
    {
        var match = catalog.Events.FirstOrDefault(item => item.Id == eventId);
        logStream.Append("Information", "GET /operational/events/{eventId}", $"Operational event requested: {eventId}");
        return match is null ? NotFound() : Ok(match);
    }

    /// <summary>
    /// Triage a batch of raw events and returns the normalized classification result.
    /// </summary>
    [HttpPost("events/triage")]
    [ProducesResponseType(typeof(EventsTriageResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<EventsTriageResponse>> TriageEvents([FromBody] EventsTriageRequest request)
    {
        var response = await triageService.TriageAsync(request);
        logStream.Append("Information", "POST /events/triage", $"Triage executed for correlation {request.CorrelationId}.");
        return Ok(response);
    }

    /// <summary>
    /// Resolves an anomaly request and returns the resulting trace summary.
    /// </summary>
    [HttpPost("anomalies/resolve")]
    [ProducesResponseType(typeof(AnomalyResolutionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AnomalyResolutionResponse>> ResolveAnomaly([FromBody] AnomalyResolutionRequest request)
    {
        var response = await resolutionService.ResolveAsync(request);
        logStream.Append("Information", "POST /anomalies/resolve", $"Resolution executed for anomaly {request.AnomalyId}.");
        return Ok(response);
    }

    /// <summary>
    /// Returns recent triage results with optional filtering and pagination.
    /// </summary>
    [HttpGet("operational/triage-history")]
    [ProducesResponseType(typeof(List<TriageHistoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TriageHistoryDto>>> GetTriageHistory(
        [FromQuery] Guid? partnerId = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/triage-history", "Triage history requested.");

        try
        {
            IEnumerable<Domain.Entities.TriagedEvent> triageResults;

            if (partnerId.HasValue && partnerId != Guid.Empty)
            {
                triageResults = await triageRepository.GetByPartnerIdAsync(partnerId.Value, limit, cancellationToken);
            }
            else
            {
                triageResults = await triageRepository.GetRecentAsync(limit, cancellationToken);
            }

            var dtos = triageResults
                .Select(t => new TriageHistoryDto
                {
                    Id = t.Id,
                    PartnerId = t.PartnerId,
                    CorrelationId = t.CorrelationId,
                    ErrorCategory = t.ErrorCategory,
                    Severity = t.Severity,
                    RemediationHint = t.RemediationHint,
                    FallbackUsed = t.FallbackUsed,
                    ModelName = t.ModelName,
                    Confidence = t.Confidence,
                    Summary = t.Summary,
                    CreatedAtUtc = t.CreatedAtUtc,
                    UpdatedAtUtc = t.UpdatedAtUtc
                })
                .ToList();

            return Ok(dtos);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/triage-history", $"Failed to retrieve triage history: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve triage history" });
        }
    }

    /// <summary>
    /// Returns a specific triage result by ID.
    /// </summary>
    [HttpGet("operational/triage/{id:guid}")]
    [ProducesResponseType(typeof(TriageHistoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TriageHistoryDto>> GetTriageById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/triage/{id}", $"Triage result requested: {id}");

        try
        {
            var triageResult = await triageRepository.GetByIdAsync(id, cancellationToken);
            if (triageResult is null)
            {
                return NotFound(new { error = $"Triage result '{id}' not found" });
            }

            var dto = new TriageHistoryDto
            {
                Id = triageResult.Id,
                PartnerId = triageResult.PartnerId,
                CorrelationId = triageResult.CorrelationId,
                ErrorCategory = triageResult.ErrorCategory,
                Severity = triageResult.Severity,
                RemediationHint = triageResult.RemediationHint,
                FallbackUsed = triageResult.FallbackUsed,
                ModelName = triageResult.ModelName,
                Confidence = triageResult.Confidence,
                Summary = triageResult.Summary,
                CreatedAtUtc = triageResult.CreatedAtUtc,
                UpdatedAtUtc = triageResult.UpdatedAtUtc
            };

            return Ok(dto);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/triage/{id}", $"Failed to retrieve triage result: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve triage result" });
        }
    }

    /// <summary>
    /// Returns recent resolution traces with optional filtering and pagination.
    /// </summary>
    [HttpGet("operational/resolution-history")]
    [ProducesResponseType(typeof(List<ResolutionHistoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ResolutionHistoryDto>>> GetResolutionHistory(
        [FromQuery] Guid? partnerId = null,
        [FromQuery] Guid? anomalyId = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/resolution-history", "Resolution history requested.");

        try
        {
            IEnumerable<Domain.Entities.ResolutionTrace> resolutionTraces;

            if (anomalyId.HasValue && anomalyId != Guid.Empty)
            {
                resolutionTraces = await resolutionRepository.GetByAnomalyIdAsync(anomalyId.Value, cancellationToken);
            }
            else if (partnerId.HasValue && partnerId != Guid.Empty)
            {
                resolutionTraces = await resolutionRepository.GetByPartnerIdAsync(partnerId.Value, limit, cancellationToken);
            }
            else
            {
                resolutionTraces = await resolutionRepository.GetRecentAsync(limit, cancellationToken);
            }

            var dtos = new List<ResolutionHistoryDto>();
            foreach (var trace in resolutionTraces)
            {
                var toolCalls = await GetToolCallsForTrace(trace.Id, cancellationToken);
                dtos.Add(new ResolutionHistoryDto
                {
                    Id = trace.Id,
                    AnomalyId = trace.AnomalyId,
                    PartnerId = trace.PartnerId,
                    ResolutionState = trace.ResolutionState,
                    RecommendedAction = trace.RecommendedAction,
                    EscalationDecision = trace.EscalationDecision,
                    Confidence = trace.Confidence,
                    TraceSummary = trace.TraceSummary,
                    ModelName = trace.ModelName,
                    StartedAtUtc = trace.StartedAtUtc,
                    CompletedAtUtc = trace.CompletedAtUtc,
                    CreatedAtUtc = trace.CreatedAtUtc,
                    ToolCalls = toolCalls
                });
            }

            return Ok(dtos);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/resolution-history", $"Failed to retrieve resolution history: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve resolution history" });
        }
    }

    /// <summary>
    /// Returns a specific resolution trace by ID.
    /// </summary>
    [HttpGet("operational/resolution/{id:guid}")]
    [ProducesResponseType(typeof(ResolutionHistoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResolutionHistoryDto>> GetResolutionById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/resolution/{id}", $"Resolution trace requested: {id}");

        try
        {
            var resolutionTrace = await resolutionRepository.GetByIdAsync(id, cancellationToken);
            if (resolutionTrace is null)
            {
                return NotFound(new { error = $"Resolution trace '{id}' not found" });
            }

            var toolCalls = await GetToolCallsForTrace(id, cancellationToken);

            var dto = new ResolutionHistoryDto
            {
                Id = resolutionTrace.Id,
                AnomalyId = resolutionTrace.AnomalyId,
                PartnerId = resolutionTrace.PartnerId,
                ResolutionState = resolutionTrace.ResolutionState,
                RecommendedAction = resolutionTrace.RecommendedAction,
                EscalationDecision = resolutionTrace.EscalationDecision,
                Confidence = resolutionTrace.Confidence,
                TraceSummary = resolutionTrace.TraceSummary,
                ModelName = resolutionTrace.ModelName,
                StartedAtUtc = resolutionTrace.StartedAtUtc,
                CompletedAtUtc = resolutionTrace.CompletedAtUtc,
                CreatedAtUtc = resolutionTrace.CreatedAtUtc,
                ToolCalls = toolCalls
            };

            return Ok(dto);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/resolution/{id}", $"Failed to retrieve resolution trace: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve resolution trace" });
        }
    }

    /// <summary>
    /// Returns detailed agent actions (tool calls with full mocked results) for an anomaly.
    /// This shows what the agent is doing: health checks, tickets, notifications, escalations.
    /// </summary>
    [HttpGet("operational/anomalies/{anomalyId:guid}/agent-actions")]
    [ProducesResponseType(typeof(List<AgentActionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<AgentActionDto>>> GetAgentActions(
        [FromRoute] Guid anomalyId,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/anomalies/{anomalyId}/agent-actions", $"Agent actions requested for anomaly: {anomalyId}");

        try
        {
            var anomaly = await dbContext.Anomalies
                .FirstOrDefaultAsync(a => a.Id == anomalyId, cancellationToken);

            if (anomaly is null)
            {
                return NotFound(new { error = $"Anomaly '{anomalyId}' not found" });
            }

            if (!anomaly.CurrentResolutionTraceId.HasValue)
            {
                return Ok(new List<AgentActionDto>());
            }

            var resolutionTrace = await dbContext.ResolutionTraces
                .FirstOrDefaultAsync(r => r.Id == anomaly.CurrentResolutionTraceId.Value, cancellationToken);

            if (resolutionTrace is null)
            {
                return Ok(new List<AgentActionDto>());
            }

            var toolCalls = await dbContext.ToolCallRecords
                .Where(t => t.ResolutionTraceId == resolutionTrace.Id)
                .OrderBy(t => t.StartedAtUtc)
                .ToListAsync(cancellationToken);

            var actions = toolCalls
                .Select(t => new AgentActionDto
                {
                    Id = t.Id,
                    ToolName = t.ToolName,
                    Status = t.Succeeded ? "Completed" : "Failed",
                    ExecutedAtUtc = t.StartedAtUtc,
                    DurationMs = t.CompletedAtUtc.HasValue ? (int)(t.CompletedAtUtc.Value - t.StartedAtUtc).TotalMilliseconds : 0,
                    Result = string.IsNullOrEmpty(t.ToolAction) ? new Dictionary<string, object>() :
                        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(t.ToolAction) ?? new()
                })
                .ToList();

            return Ok(actions);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/anomalies/{anomalyId}/agent-actions", $"Failed to retrieve agent actions: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve agent actions" });
        }
    }

    private async Task<List<ToolCallSummaryDto>> GetToolCallsForTrace(Guid traceId, CancellationToken cancellationToken = default)
    {
        var toolCalls = await dbContext.ToolCallRecords
            .Where(t => t.ResolutionTraceId == traceId)
            .OrderBy(t => t.StartedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return toolCalls
            .Select(t => new ToolCallSummaryDto
            {
                Id = t.Id,
                ToolName = t.ToolName,
                ToolAction = t.ToolAction,
                Succeeded = t.Succeeded,
                StartedAtUtc = t.StartedAtUtc,
                CompletedAtUtc = t.CompletedAtUtc
            })
            .ToList();
    }

    /// <summary>
    /// Admin endpoint: Truncates all transactional data and generates random test events.
    /// Keeps Partner and foundational data intact.
    /// WARNING: NO AUTHENTICATION - for development/testing only.
    /// </summary>
    [HttpPost("admin/reset-data")]
    [ProducesResponseType(typeof(ResetDataResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ResetDataResult>> ResetData(CancellationToken cancellationToken = default)
    {
        logStream.Append("Warning", "POST /admin/reset-data", "Truncating transactional data and regenerating random events. This is a development-only endpoint.");

        try
        {
            var result = await resetDataService.ResetDataAsync();
            logStream.Append("Information", "POST /admin/reset-data", $"Reset complete: {result.EventsGenerated} events generated.");
            return Ok(result);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /admin/reset-data", $"Reset failed: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to reset data", details = ex.Message });
        }
    }

    /// <summary>
    /// Admin endpoint: Clears all transactional data only (no generation).
    /// Keeps Partner and foundational data intact.
    /// WARNING: NO AUTHENTICATION - for development/testing only.
    /// </summary>
    [HttpPost("admin/clear-data")]
    [ProducesResponseType(typeof(ClearDataResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ClearDataResult>> ClearData(CancellationToken cancellationToken = default)
    {
        logStream.Append("Warning", "POST /admin/clear-data", "Truncating all transactional data. This is a development-only endpoint.");

        try
        {
            var result = await resetDataService.ClearTransactionalDataOnlyAsync();
            logStream.Append("Information", "POST /admin/clear-data", "Data cleared successfully.");
            return Ok(result);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /admin/clear-data", $"Clear failed: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to clear data", details = ex.Message });
        }
    }

    /// <summary>
    /// Admin endpoint: Generates random test events only (no deletion).
    /// WARNING: NO AUTHENTICATION - for development/testing only.
    /// </summary>
    [HttpPost("admin/generate-events")]
    [ProducesResponseType(typeof(ResetDataResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<ResetDataResult>> GenerateEvents(CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /admin/generate-events", "Generating random test events. This is a development-only endpoint.");

        try
        {
            var result = await resetDataService.GenerateTestEventsAsync();
            logStream.Append("Information", "POST /admin/generate-events", $"Event generation complete: {result.EventsGenerated} events generated.");
            return Ok(result);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /admin/generate-events", $"Generation failed: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to generate events", details = ex.Message });
        }
    }

    /// <summary>
    /// Admin endpoint: Batch triage all pending events and create anomalies.
    /// Simulates the triage workflow for demo/testing.
    /// WARNING: NO AUTHENTICATION - for development/testing only.
    /// </summary>
    [HttpPost("admin/triage-all-events")]
    [ProducesResponseType(typeof(BatchTriageResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<BatchTriageResult>> TriageAllEvents(CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /admin/triage-all-events", "Batch triaging all pending events. This is a development-only endpoint.");

        try
        {
            var result = await resetDataService.TriageAllPendingEventsAsync();
            logStream.Append("Information", "POST /admin/triage-all-events",
                $"Batch triage complete: {result.EventsTriaged} events triaged, {result.AnomaliesCreated} anomalies created.");
            return Ok(result);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /admin/triage-all-events", $"Batch triage failed: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to triage events", details = ex.Message });
        }
    }

    /// <summary>
    /// Get dashboard statistics: success rate, escalation rate, event counts, anomaly counts.
    /// </summary>
    [HttpGet("operational/stats")]
    [ProducesResponseType(typeof(DashboardStatsDto), StatusCodes.Status200OK)]
    public ActionResult<DashboardStatsDto> GetDashboardStats()
    {
        logStream.Append("Information", "GET /operational/stats", "Dashboard stats requested.");

        try
        {
            var totalEvents = dbContext.RawEvents.Count();
            var pendingEvents = dbContext.RawEvents.Count(e => e.Status == "Pending");
            var triagedEvents = dbContext.RawEvents.Count(e => e.Status == "Triaged");

            var totalAnomalies = dbContext.Anomalies.Count();
            var openAnomalies = dbContext.Anomalies.Count(a => a.ResolutionStatus == "Open");
            var resolvedAnomalies = dbContext.Anomalies.Count(a => a.ResolutionStatus == "Resolved");
            var escalatedAnomalies = dbContext.Anomalies.Count(a => a.ResolutionOutcome == "Escalated");

            var successRate = totalAnomalies > 0 ? (decimal)resolvedAnomalies / totalAnomalies * 100 : 0;
            var escalationRate = totalAnomalies > 0 ? (decimal)escalatedAnomalies / totalAnomalies * 100 : 0;

            var resolvedWithTime = dbContext.Anomalies
                .Where(a => a.ResolvedAtUtc.HasValue)
                .AsEnumerable()
                .Select(a => (int)(a.ResolvedAtUtc.Value - a.DetectedAtUtc).TotalMinutes)
                .ToList();
            var avgResolutionTime = resolvedWithTime.Any() ? (int)resolvedWithTime.Average() : 0;

            // Calculate partner breakdown
            var allAnomalies = dbContext.Anomalies.ToList();
            var allEvents = dbContext.RawEvents.ToList();
            var partners = dbContext.Partners.ToList();

            var partnerBreakdown = partners
                .Select(p => {
                    var partnerAnomalies = allAnomalies.Where(a => a.PartnerId == p.Id).ToList();
                    var partnerResolvedCount = partnerAnomalies.Count(a => a.ResolutionStatus == "Resolved");
                    var partnerSuccessRate = partnerAnomalies.Any()
                        ? Math.Round((decimal)partnerResolvedCount / partnerAnomalies.Count() * 100, 2)
                        : 0m;

                    var partnerResolvedWithTime = partnerAnomalies
                        .Where(a => a.ResolvedAtUtc.HasValue)
                        .Select(a => (int)(a.ResolvedAtUtc.Value - a.DetectedAtUtc).TotalMinutes)
                        .ToList();
                    var partnerAvgTime = partnerResolvedWithTime.Any() ? (int)partnerResolvedWithTime.Average() : 0;

                    return new PartnerStatsDto
                    {
                        PartnerId = p.Id,
                        PartnerName = p.PartnerName,
                        EventsGenerated = allEvents.Count(e => e.PartnerId == p.Id),
                        AnomaliesCreated = partnerAnomalies.Count,
                        AnomaliesResolved = partnerResolvedCount,
                        SuccessRatePercent = partnerSuccessRate,
                        AverageResolutionTimeMinutes = partnerAvgTime
                    };
                })
                .OrderByDescending(x => x.SuccessRatePercent)
                .ToList();

            var stats = new DashboardStatsDto
            {
                TotalEvents = totalEvents,
                PendingEvents = pendingEvents,
                TriagedEvents = triagedEvents,
                TotalAnomalies = totalAnomalies,
                OpenAnomalies = openAnomalies,
                ResolvedAnomalies = resolvedAnomalies,
                EscalatedAnomalies = escalatedAnomalies,
                SuccessRatePercent = Math.Round(successRate, 2),
                EscalationRatePercent = Math.Round(escalationRate, 2),
                AverageResolutionTimeMinutes = avgResolutionTime,
                LastRefreshUtc = DateTimeOffset.UtcNow,
                PartnerBreakdown = partnerBreakdown
            };

            return Ok(stats);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/stats", $"Failed to get stats: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to get stats" });
        }
    }

    /// <summary>
    /// Mark an anomaly as resolved with optional outcome.
    /// </summary>
    [HttpPost("anomalies/{anomalyId:guid}/mark-resolved")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MarkAnomalyResolved(
        [FromRoute] Guid anomalyId,
        [FromBody] MarkResolvedRequest request,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /anomalies/{id}/mark-resolved", $"Marking anomaly {anomalyId} as resolved.");

        try
        {
            var anomaly = await dbContext.Anomalies.FirstOrDefaultAsync(a => a.Id == anomalyId, cancellationToken);
            if (anomaly is null)
            {
                return NotFound(new { error = $"Anomaly '{anomalyId}' not found" });
            }

            anomaly.ResolutionStatus = "Resolved";
            anomaly.ResolutionOutcome = request.Outcome ?? "Manual-Resolved";
            anomaly.ResolvedAtUtc = DateTimeOffset.UtcNow;
            anomaly.UpdatedAtUtc = DateTimeOffset.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);

            logStream.Append("Information", "POST /anomalies/{id}/mark-resolved",
                $"Anomaly marked as resolved with outcome: {anomaly.ResolutionOutcome}");

            return Ok(new { success = true, anomalyId, outcome = anomaly.ResolutionOutcome });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /anomalies/{id}/mark-resolved", $"Failed to mark resolved: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to mark resolved" });
        }
    }
}

public sealed class MarkResolvedRequest
{
    public string? Outcome { get; set; }
}
