using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Domain.Entities;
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
    /// Retrieve all active partners from the catalog.
    /// </summary>
    /// <remarks>
    /// Returns a complete list of all active partners configured in the system. This data is used by the operational
    /// dashboard to display partner information, map events to partners, and calculate partner-specific metrics.
    ///
    /// The response includes:
    /// - Partner ID: Unique identifier for the partner
    /// - Partner Name: Display name of the partner
    /// - Partner Code: Short code used for integrations
    /// - Partner Tier: Service tier classification (Gold, Silver, Bronze)
    /// - Source System: System of record for partner data
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/partners HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// [
    ///   {
    ///     "id": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    ///     "partnerName": "Acme Corp",
    ///     "partnerCode": "ACME",
    ///     "partnerTier": "Gold",
    ///     "sourceSystem": "SAP",
    ///     "isActive": true
    ///   }
    /// ]
    /// ```
    /// </remarks>
    /// <returns>List of partner profiles with active status</returns>
    /// <response code="200">Returns the list of all active partners</response>
    [HttpGet("operational/partners")]
    [ProducesResponseType(typeof(IReadOnlyList<PartnerProfile>), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public ActionResult<IReadOnlyList<PartnerProfile>> GetPartners()
    {
        logStream.Append("Information", "GET /operational/partners", "Partner catalog requested.");
        return Ok(catalog.Partners);
    }

    /// <summary>
    /// Retrieve all active anomalies detected in the operational system.
    /// </summary>
    /// <remarks>
    /// Returns a comprehensive list of all detected anomalies with their current status and resolution information.
    /// Anomalies are automatically generated when events trigger severity thresholds or pattern detections.
    ///
    /// Key Fields:
    /// - Id: Unique anomaly identifier
    /// - PartnerId: Associated partner for this anomaly
    /// - Title: Human-readable anomaly name
    /// - Status: Current resolution status (Open, Resolved, Escalated, Deferred)
    /// - Severity: Numeric severity level (1-5, where 5 is critical)
    /// - DetectedAtUtc: Timestamp when anomaly was first detected
    /// - Summary: Detailed description or LLM analysis of the anomaly
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/anomalies HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// [
    ///   {
    ///     "id": "0e1c8558-7ae7-44cb-bc41-0520c6aa8bc7",
    ///     "partnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    ///     "title": "Payment Authorization Failure",
    ///     "status": "Open",
    ///     "severity": 4,
    ///     "detectedAtUtc": "2026-07-09T05:35:00Z",
    ///     "summary": "LLM recommends: Verify partner authentication credentials and retry payment processing"
    ///   }
    /// ]
    /// ```
    ///
    /// **Severity Levels**:
    /// - 1: Informational (no action required)
    /// - 2: Low (monitor but non-urgent)
    /// - 3: Medium (should investigate)
    /// - 4: High (urgent investigation needed)
    /// - 5: Critical (immediate escalation)
    /// </remarks>
    /// <returns>List of active anomaly summaries</returns>
    /// <response code="200">Returns all detected anomalies</response>
    [HttpGet("operational/anomalies")]
    [ProducesResponseType(typeof(IReadOnlyList<AnomalySummary>), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public ActionResult<IReadOnlyList<AnomalySummary>> GetAnomalies()
    {
        logStream.Append("Information", "GET /operational/anomalies", "Anomaly catalog requested.");
        var anomalies = dbContext.Anomalies
            .Select(a => new AnomalySummary
            {
                Id = a.Id,
                PartnerId = a.PartnerId,
                CorrelationId = a.CorrelationId,
                AnomalyType = a.AnomalyType,
                Title = a.Title,
                Status = a.ResolutionStatus,
                Severity = a.Severity,
                DetectedAtUtc = a.DetectedAtUtc,
                ResolvedAtUtc = a.ResolvedAtUtc,
                ResolutionStatus = a.ResolutionStatus,
                ResolutionOutcome = a.ResolutionOutcome,
                Summary = !string.IsNullOrEmpty(a.Description) ? a.Description : $"Anomaly detected on {a.DetectedAtUtc:yyyy-MM-dd HH:mm:ss} UTC"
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
                NormalizedSummary = !string.IsNullOrWhiteSpace(e.Description) ? e.Description : e.EventType,
                Severity = 0,
                Classification = e.Status
            })
            .ToList();
        return Ok(events);
    }

    /// <summary>
    /// Retrieve a specific event by its unique identifier.
    /// </summary>
    /// <remarks>
    /// Returns detailed information about a single event, including:
    /// - Event source and format
    /// - Timestamps (observed vs received)
    /// - Correlation ID for tracing
    /// - Raw payload for debugging
    /// - Classification and severity
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/events/efca8c00-2ec1-44b1-8274-146095fa445a HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// {
    ///   "id": "efca8c00-2ec1-44b1-8274-146095fa445a",
    ///   "partnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    ///   "correlationId": "corr-12345-abcde",
    ///   "sourceSystem": "SAP",
    ///   "sourceFormat": "JSON",
    ///   "eventType": "InvoicePayment",
    ///   "externalReference": "INV-2026-001",
    ///   "observedAtUtc": "2026-07-09T05:30:00Z",
    ///   "receivedAtUtc": "2026-07-09T05:31:00Z",
    ///   "rawPayload": "{...}",
    ///   "normalizedSummary": "Invoice payment processed",
    ///   "severity": 2,
    ///   "classification": "Normal"
    /// }
    /// ```
    /// </remarks>
    /// <param name="eventId">The unique identifier of the event to retrieve</param>
    /// <returns>Event details if found</returns>
    /// <response code="200">Returns the event details</response>
    /// <response code="404">Event not found with the provided ID</response>
    [HttpGet("operational/events/{eventId:guid}")]
    [ProducesResponseType(typeof(OperationalEventRecord), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [Produces("application/json")]
    public ActionResult<OperationalEventRecord> GetEvent([FromRoute] Guid eventId)
    {
        logStream.Append("Information", "GET /operational/events/{eventId}", $"Operational event requested: {eventId}");
        var match = dbContext.RawEvents
            .Where(e => e.Id == eventId)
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
                NormalizedSummary = !string.IsNullOrWhiteSpace(e.Description) ? e.Description : e.EventType,
                Severity = 0,
                Classification = e.Status
            })
            .FirstOrDefault();
        return match is null ? NotFound() : Ok(match);
    }

    /// <summary>
    /// Retrieve a specific partner profile by ID.
    /// </summary>
    /// <remarks>
    /// Returns detailed partner information including tier classification, system of record, and active status.
    /// Use this endpoint when you need to fetch a single partner's complete profile.
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/partners/6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01 HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// {
    ///   "id": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    ///   "partnerName": "Acme Corp",
    ///   "partnerCode": "ACME",
    ///   "partnerTier": "Gold",
    ///   "sourceSystem": "SAP",
    ///   "isActive": true
    /// }
    /// ```
    /// </remarks>
    /// <param name="id">The unique identifier of the partner</param>
    /// <returns>Partner profile if found</returns>
    /// <response code="200">Returns the partner profile</response>
    /// <response code="404">Partner not found with the provided ID</response>
    [HttpGet("operational/partners/{id:guid}")]
    [ProducesResponseType(typeof(PartnerProfile), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [Produces("application/json")]
    public ActionResult<PartnerProfile> GetPartner([FromRoute] Guid id)
    {
        logStream.Append("Information", "GET /operational/partners/{id}", $"Partner requested: {id}");
        var partner = catalog.Partners.FirstOrDefault(p => p.Id == id);
        return partner is null ? NotFound() : Ok(partner);
    }

    /// <summary>
    /// Retrieve a specific anomaly with full details and resolution information.
    /// </summary>
    /// <remarks>
    /// Returns comprehensive anomaly details including:
    /// - Anomaly title and detailed summary
    /// - Associated partner and triage event
    /// - Current resolution status
    /// - Severity level (1-5)
    /// - Detection timestamp
    /// - LLM analysis and recommendations
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/anomalies/0e1c8558-7ae7-44cb-bc41-0520c6aa8bc7 HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// {
    ///   "id": "0e1c8558-7ae7-44cb-bc41-0520c6aa8bc7",
    ///   "partnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    ///   "title": "Payment Authorization Failure",
    ///   "status": "Open",
    ///   "severity": 4,
    ///   "detectedAtUtc": "2026-07-09T05:35:00Z",
    ///   "summary": "LLM recommends: Verify partner authentication credentials and retry payment processing"
    /// }
    /// ```
    ///
    /// **Status Values**:
    /// - Open: Requires action
    /// - Resolved: Successfully handled
    /// - Escalated: Forwarded to management
    /// - Deferred: Pending resources/approval
    /// </remarks>
    /// <param name="id">The unique identifier of the anomaly</param>
    /// <returns>Anomaly details if found</returns>
    /// <response code="200">Returns the anomaly details</response>
    /// <response code="404">Anomaly not found with the provided ID</response>
    [HttpGet("operational/anomalies/{id:guid}")]
    [ProducesResponseType(typeof(AnomalySummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [Produces("application/json")]
    public ActionResult<AnomalySummary> GetAnomaly([FromRoute] Guid id)
    {
        logStream.Append("Information", "GET /operational/anomalies/{id}", $"Anomaly requested: {id}");
        var anomaly = dbContext.Anomalies
            .Where(a => a.Id == id)
            .Select(a => new AnomalySummary
            {
                Id = a.Id,
                PartnerId = a.PartnerId,
                CorrelationId = a.CorrelationId,
                AnomalyType = a.AnomalyType,
                Title = a.Title,
                Status = a.ResolutionStatus,
                Severity = a.Severity,
                DetectedAtUtc = a.DetectedAtUtc,
                ResolvedAtUtc = a.ResolvedAtUtc,
                ResolutionStatus = a.ResolutionStatus,
                ResolutionOutcome = a.ResolutionOutcome,
                Summary = !string.IsNullOrEmpty(a.Description) ? a.Description : $"Anomaly detected on {a.DetectedAtUtc:yyyy-MM-dd HH:mm:ss} UTC"
            })
            .FirstOrDefault();
        return anomaly is null ? NotFound() : Ok(anomaly);
    }

    /// <summary>
    /// Triage a batch of raw events and returns the normalized classification result.
    /// </summary>
    [HttpPost("events/triage")]
    [ProducesResponseType(typeof(EventsTriageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<EventsTriageResponse>> TriageEvents([FromBody] EventsTriageRequest request)
    {
        try
        {
            // Validate request
            if (request == null)
                return BadRequest(new { error = "Request body cannot be null" });

            if (request.PartnerId == Guid.Empty)
                return BadRequest(new { error = "PartnerId is required and cannot be empty" });

            if (string.IsNullOrWhiteSpace(request.CorrelationId))
                return BadRequest(new { error = "CorrelationId is required" });

            if (string.IsNullOrWhiteSpace(request.SourceSystem))
                return BadRequest(new { error = "SourceSystem is required" });

            if (request.Events == null || request.Events.Count == 0)
                return BadRequest(new { error = "Events array cannot be empty - at least one event must be provided" });

            var response = await triageService.TriageAsync(request);
            logStream.Append("Information", "POST /events/triage", $"Triage executed for correlation {request.CorrelationId}.");
            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            logStream.Append("Error", "POST /events/triage", $"Validation error: {ex.Message}");
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /events/triage", $"Unexpected error: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to triage events" });
        }
    }

    /// <summary>
    /// Resolves an anomaly request and returns the resulting trace summary.
    /// </summary>
    [HttpPost("anomalies/resolve")]
    [ProducesResponseType(typeof(AnomalyResolutionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<AnomalyResolutionResponse>> ResolveAnomaly([FromBody] AnomalyResolutionRequest request)
    {
        try
        {
            // Validate request
            if (request == null)
                return BadRequest(new { error = "Request body cannot be null" });

            if (request.AnomalyId == Guid.Empty)
                return BadRequest(new { error = "AnomalyId is required and cannot be empty" });

            // Look up anomaly to get partner if not provided
            var anomaly = await dbContext.Anomalies
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == request.AnomalyId);

            if (anomaly == null)
                return NotFound(new { error = $"Anomaly '{request.AnomalyId}' not found" });

            // Use provided partner ID or look it up from anomaly
            if (request.PartnerId == Guid.Empty)
                request.PartnerId = anomaly.PartnerId;

            var response = await resolutionService.ResolveAsync(request);
            logStream.Append("Information", "POST /anomalies/resolve", $"Resolution executed for anomaly {request.AnomalyId}.");
            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            logStream.Append("Error", "POST /anomalies/resolve", $"Validation error: {ex.Message}");
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "POST /anomalies/resolve", $"Unexpected error: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to resolve anomaly" });
        }
    }

    /// <summary>
    /// Returns recent triage results with optional filtering and pagination.
    /// </summary>
    [HttpGet("operational/triage-history")]
    [ProducesResponseType(typeof(List<TriageHistoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<TriageHistoryDto>>> GetTriageHistory(
        [FromQuery] Guid? partnerId = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        // Validate limit parameter
        if (limit < 0)
            return BadRequest(new { error = "Limit parameter must be non-negative (>= 0)" });

        if (limit > 1000)
            limit = 1000; // Cap maximum limit to prevent resource exhaustion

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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<ResolutionHistoryDto>>> GetResolutionHistory(
        [FromQuery] Guid? partnerId = null,
        [FromQuery] Guid? anomalyId = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        // Validate limit parameter
        if (limit < 0)
            return BadRequest(new { error = "Limit parameter must be non-negative (>= 0)" });

        if (limit > 1000)
            limit = 1000; // Cap maximum limit to prevent resource exhaustion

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
                    PromptVersion = trace.PromptVersion,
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
                PromptVersion = resolutionTrace.PromptVersion,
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
    /// Retrieve all automated resolution actions taken by the anomaly resolution agent.
    /// </summary>
    /// <remarks>
    /// Returns a chronological list of all tool invocations and actions performed by the agentic resolver
    /// for a specific anomaly, including:
    /// - Health check results
    /// - Support ticket creations
    /// - Notifications sent
    /// - Escalation triggers
    /// - Automated resolutions attempted
    ///
    /// Each action includes:
    /// - Tool name/type
    /// - Action parameters
    /// - Result/outcome
    /// - Execution timestamp
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/anomalies/0e1c8558-7ae7-44cb-bc41-0520c6aa8bc7/agent-actions HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// [
    ///   {
    ///     "action": "HealthCheck",
    ///     "result": {
    ///       "serviceName": "PaymentGateway",
    ///       "status": "Unhealthy",
    ///       "latency": 5000
    ///     },
    ///     "outcome": "Failed"
    ///   },
    ///   {
    ///     "action": "CreateSupportTicket",
    ///     "result": {
    ///       "ticketId": "TICKET-12345",
    ///       "priority": "High",
    ///       "assignee": "ops-team"
    ///     },
    ///     "outcome": "Success"
    ///   }
    /// ]
    /// ```
    ///
    /// **Response Codes**:
    /// - 200: Successfully retrieved agent actions
    /// - 404: Anomaly not found
    /// - 500: Error retrieving or deserializing actions
    /// </remarks>
    /// <param name="anomalyId">The anomaly ID to retrieve agent actions for</param>
    /// <param name="cancellationToken">Cancellation token for async operations</param>
    /// <returns>List of agent actions performed on the anomaly</returns>
    /// <response code="200">Returns agent actions</response>
    /// <response code="404">Anomaly not found</response>
    /// <response code="500">Error retrieving actions</response>
    [HttpGet("operational/anomalies/{anomalyId:guid}/agent-actions")]
    [ProducesResponseType(typeof(List<AgentActionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    [Produces("application/json")]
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
                .Select(t => {
                    Dictionary<string, object> result = new();
                    if (t != null && !string.IsNullOrEmpty(t.ResponseJson))
                    {
                        try
                        {
                            var deserializedResult = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(t.ResponseJson);
                            result = deserializedResult ?? new();
                        }
                        catch (System.Text.Json.JsonException ex)
                        {
                            logStream.Append("Warning", "GET /operational/anomalies/{anomalyId}/agent-actions",
                                $"Failed to deserialize tool response: {ex.Message}");
                            result = new Dictionary<string, object> { { "action", t.ToolAction } };
                        }
                        catch (Exception ex)
                        {
                            logStream.Append("Warning", "GET /operational/anomalies/{anomalyId}/agent-actions",
                                $"Unexpected error deserializing tool response: {ex.Message}");
                            result = new Dictionary<string, object> { { "error", "Failed to parse action" } };
                        }
                    }
                    return new AgentActionDto
                    {
                        Id = t?.Id ?? Guid.Empty,
                        ToolName = t?.ToolName ?? string.Empty,
                        Status = (t?.Succeeded ?? false) ? "Completed" : "Failed",
                        ExecutedAtUtc = t?.StartedAtUtc ?? DateTimeOffset.UtcNow,
                        DurationMs = (t?.CompletedAtUtc.HasValue ?? false) ? (int)(t.CompletedAtUtc.Value - t.StartedAtUtc).TotalMilliseconds : 0,
                        Result = result
                    };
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

    [HttpGet("operational/agent-actions")]
    [ProducesResponseType(typeof(List<AgentActionDto>), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public async Task<ActionResult<List<AgentActionDto>>> GetAllAgentActions(
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/agent-actions", $"All recent agent actions requested (limit: {limit})");

        try
        {
            if (dbContext.ToolCallRecords == null)
            {
                logStream.Append("Warning", "GET /operational/agent-actions", "ToolCallRecords is null");
                return Ok(new List<AgentActionDto>());
            }

            var toolCalls = await dbContext.ToolCallRecords
                .OrderByDescending(t => t.StartedAtUtc)
                .Take(limit)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            var actions = toolCalls?
                .Where(t => t != null)
                .Select(t => {
                    Dictionary<string, object> result = new();
                    if (!string.IsNullOrEmpty(t.ResponseJson))
                    {
                        try
                        {
                            var deserialized = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(t.ResponseJson);
                            result = deserialized ?? new();
                        }
                        catch (System.Text.Json.JsonException)
                        {
                            result = new Dictionary<string, object> { { "action", t.ToolAction } };
                        }
                        catch
                        {
                            result = new Dictionary<string, object> { { "error", "Failed to parse action" } };
                        }
                    }
                    return new AgentActionDto
                    {
                        Id = t.Id,
                        ToolName = t.ToolName ?? string.Empty,
                        Status = t.Succeeded ? "Completed" : "Failed",
                        ExecutedAtUtc = t.StartedAtUtc,
                        DurationMs = t.CompletedAtUtc.HasValue
                            ? (int)(t.CompletedAtUtc.Value - t.StartedAtUtc).TotalMilliseconds
                            : 0,
                        Result = result
                    };
                }).ToList() ?? new();

            return Ok(actions);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/agent-actions", $"Failed to retrieve agent actions: {ex.Message}");
            return Ok(new List<AgentActionDto>());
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
    public async Task<ActionResult<ResetDataResult>> GenerateEvents([FromQuery] int count = 1, CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "POST /admin/generate-events", $"Generating {count} test event(s). This is a development-only endpoint.");

        try
        {
            var result = await resetDataService.GenerateTestEventsAsync(count);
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
    /// Retrieve comprehensive operational dashboard statistics and KPIs.
    /// </summary>
    /// <remarks>
    /// Returns aggregated metrics for the operational dashboard, including event and anomaly counts,
    /// resolution rates, escalation metrics, and per-partner breakdown statistics. All metrics are
    /// calculated from the database in real-time.
    ///
    /// **Key Metrics**:
    /// - **Event Metrics**: Total events, pending events, triaged events
    /// - **Anomaly Metrics**: Total anomalies, open anomalies, resolved anomalies, escalated anomalies
    /// - **Performance Metrics**: Success rate (resolved/total %), escalation rate (escalated/total %)
    /// - **Resolution Metrics**: Average time to resolution (in minutes)
    /// - **Partner Breakdown**: Per-partner event and anomaly statistics
    ///
    /// **Example Request**:
    /// ```
    /// GET /operational/stats HTTP/1.1
    /// Host: localhost:5000
    /// Accept: application/json
    /// ```
    ///
    /// **Example Response**:
    /// ```json
    /// {
    ///   "totalEvents": 150,
    ///   "pendingEvents": 5,
    ///   "triagedEvents": 145,
    ///   "totalAnomalies": 12,
    ///   "openAnomalies": 3,
    ///   "resolvedAnomalies": 8,
    ///   "escalatedAnomalies": 1,
    ///   "successRatePercent": 66.67,
    ///   "escalationRatePercent": 8.33,
    ///   "averageResolutionTimeMinutes": 45,
    ///   "lastRefreshUtc": "2026-07-09T05:40:00Z",
    ///   "partnerBreakdown": [
    ///     {
    ///       "partnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    ///       "partnerName": "Acme Corp",
    ///       "eventsGenerated": 100,
    ///       "anomaliesCreated": 8,
    ///       "anomaliesResolved": 5,
    ///       "successRatePercent": 62.50,
    ///       "averageResolutionTimeMinutes": 40
    ///     }
    ///   ]
    /// }
    /// ```
    ///
    /// **Performance**:
    /// - Response time: typically 500-700ms
    /// - All calculations performed server-side
    /// - Supports 10,000+ events and anomalies
    /// </remarks>
    /// <returns>Dashboard statistics object with system-wide and per-partner metrics</returns>
    /// <response code="200">Returns dashboard statistics</response>
    /// <response code="500">Returns error if stats calculation fails</response>
    [HttpGet("operational/stats")]
    [ProducesResponseType(typeof(DashboardStatsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    [Produces("application/json")]
    public ActionResult<DashboardStatsDto> GetDashboardStats()
    {
        logStream.Append("Information", "GET /operational/stats", "Dashboard stats requested.");

        try
        {
            // Add pagination/limits to prevent memory exhaustion
            const int maxRecords = 10000;

            if (dbContext.RawEvents == null || dbContext.Anomalies == null || dbContext.Partners == null)
            {
                logStream.Append("Error", "GET /operational/stats", "Database context is not properly initialized");
                return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Database context error" });
            }

            var events = dbContext.RawEvents.Take(maxRecords).ToList();
            var anomalies = dbContext.Anomalies.Take(maxRecords).ToList();
            var partners = dbContext.Partners.Take(maxRecords).ToList();

            var totalEvents = events?.Count ?? 0;
            var pendingEvents = events?.Count(e => e?.Status == "Pending") ?? 0;
            var triagedEvents = events?.Count(e => e?.Status == "Triaged") ?? 0;

            var totalAnomalies = anomalies?.Count ?? 0;
            var openAnomalies = anomalies?.Count(a => a?.ResolutionStatus == "Open") ?? 0;
            var resolvedAnomalies = anomalies?.Count(a => a?.ResolutionStatus == "Resolved") ?? 0;
            var escalatedAnomalies = anomalies?.Count(a => a?.ResolutionOutcome == "Escalated") ?? 0;

            var successRate = totalAnomalies > 0 ? (decimal)resolvedAnomalies / totalAnomalies * 100 : 0;
            var escalationRate = totalAnomalies > 0 ? (decimal)escalatedAnomalies / totalAnomalies * 100 : 0;

            var resolvedAnomaliesList = anomalies?
                .Where(a => a != null && a.ResolvedAtUtc.HasValue)
                .ToList() ?? new();

            int avgResolutionTime = 0;
            if (resolvedAnomaliesList.Any())
            {
                try
                {
                    var totalMinutes = resolvedAnomaliesList
                        .Where(a => a.ResolvedAtUtc.HasValue)
                        .Sum(a => (a.ResolvedAtUtc!.Value - a.DetectedAtUtc).TotalMinutes);
                    avgResolutionTime = (int)(totalMinutes / resolvedAnomaliesList.Count);
                }
                catch
                {
                    avgResolutionTime = 0;
                }
            }

            var partnerBreakdown = partners?
                .Where(p => p != null)
                .Select(p => {
                    var partnerEvents = events?.Where(e => e != null && e.PartnerId == p.Id).ToList() ?? new();
                    var partnerAnomalies = anomalies?.Where(a => a != null && a.PartnerId == p.Id).ToList() ?? new();
                    var resolvedCount = partnerAnomalies.Count(a => a?.ResolutionStatus == "Resolved");
                    var anomalyCount = partnerAnomalies.Count;
                    var successRate = anomalyCount > 0 ? Math.Round((decimal)resolvedCount / anomalyCount * 100, 2) : 0m;

                    var partnerResolved = partnerAnomalies
                        .Where(a => a != null && a.ResolvedAtUtc.HasValue)
                        .ToList();

                    int avgTime = 0;
                    if (partnerResolved.Any())
                    {
                        try
                        {
                            var totalMinutes = partnerResolved
                                .Where(a => a.ResolvedAtUtc.HasValue)
                                .Sum(a => (a.ResolvedAtUtc!.Value - a.DetectedAtUtc).TotalMinutes);
                            avgTime = (int)(totalMinutes / partnerResolved.Count);
                        }
                        catch
                        {
                            avgTime = 0;
                        }
                    }

                    return new PartnerStatsDto
                    {
                        PartnerId = p.Id,
                        PartnerName = !string.IsNullOrEmpty(p.PartnerName) ? p.PartnerName : "Unknown",
                        EventsGenerated = partnerEvents.Count,
                        AnomaliesCreated = anomalyCount,
                        AnomaliesResolved = resolvedCount,
                        SuccessRatePercent = successRate,
                        AverageResolutionTimeMinutes = avgTime
                    };
                })
                .OrderByDescending(x => x.SuccessRatePercent)
                .ToList() ?? new();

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

    /// <summary>
    /// Retrieve complete audit trail for an anomaly.
    /// Shows all LLM prompts, responses, tool calls, and state changes.
    /// </summary>
    [HttpGet("operational/anomalies/{anomalyId:guid}/audit-trail")]
    [ProducesResponseType(typeof(List<AuditLogDto>), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public async Task<ActionResult<List<AuditLogDto>>> GetAnomalyAuditTrail(
        [FromRoute] Guid anomalyId,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/anomalies/{anomalyId}/audit-trail", $"Audit trail requested for anomaly: {anomalyId}");

        try
        {
            var auditLogs = await dbContext.AuditLogs
                .Where(a => a.AnomalyId == anomalyId)
                .OrderBy(a => a.ExecutedAtUtc)
                .Select(a => new AuditLogDto
                {
                    Id = a.Id,
                    AnomalyId = a.AnomalyId,
                    TriagedEventId = a.TriagedEventId,
                    PartnerId = a.PartnerId,
                    CorrelationId = a.CorrelationId,
                    EventType = a.EventType,
                    Action = a.Action,
                    InitialState = a.InitialState,
                    FinalState = a.FinalState,
                    LlmPromptSent = a.LlmPromptSent,
                    LlmResponseReceived = a.LlmResponseReceived,
                    Reasoning = a.Reasoning,
                    ToolName = a.ToolName,
                    ToolInput = a.ToolInput,
                    ToolOutput = a.ToolOutput,
                    Success = a.Success,
                    ErrorMessage = a.ErrorMessage,
                    ExecutedAtUtc = a.ExecutedAtUtc,
                    CreatedAtUtc = a.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

            return Ok(auditLogs);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/anomalies/{anomalyId}/audit-trail", $"Failed to retrieve audit trail: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve audit trail" });
        }
    }

    /// <summary>
    /// Retrieve complete audit trail for a triaged event.
    /// Shows all LLM interactions, classifications, and state changes.
    /// </summary>
    [HttpGet("operational/triage/{triagedEventId:guid}/audit-trail")]
    [ProducesResponseType(typeof(List<AuditLogDto>), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public async Task<ActionResult<List<AuditLogDto>>> GetTriageAuditTrail(
        [FromRoute] Guid triagedEventId,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/triage/{triagedEventId}/audit-trail", $"Audit trail requested for triage: {triagedEventId}");

        try
        {
            var auditLogs = await dbContext.AuditLogs
                .Where(a => a.TriagedEventId == triagedEventId)
                .OrderBy(a => a.ExecutedAtUtc)
                .Select(a => new AuditLogDto
                {
                    Id = a.Id,
                    AnomalyId = a.AnomalyId,
                    TriagedEventId = a.TriagedEventId,
                    PartnerId = a.PartnerId,
                    CorrelationId = a.CorrelationId,
                    EventType = a.EventType,
                    Action = a.Action,
                    InitialState = a.InitialState,
                    FinalState = a.FinalState,
                    LlmPromptSent = a.LlmPromptSent,
                    LlmResponseReceived = a.LlmResponseReceived,
                    Reasoning = a.Reasoning,
                    ToolName = a.ToolName,
                    ToolInput = a.ToolInput,
                    ToolOutput = a.ToolOutput,
                    Success = a.Success,
                    ErrorMessage = a.ErrorMessage,
                    ExecutedAtUtc = a.ExecutedAtUtc,
                    CreatedAtUtc = a.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

            return Ok(auditLogs);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/triage/{triagedEventId}/audit-trail", $"Failed to retrieve audit trail: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve audit trail" });
        }
    }

    /// <summary>
    /// Retrieve all audit logs by correlation ID.
    /// Shows complete flow for a single business event across all systems.
    /// </summary>
    [HttpGet("operational/audit-trail")]
    [ProducesResponseType(typeof(List<AuditLogDto>), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public async Task<ActionResult<List<AuditLogDto>>> GetAuditTrailByCorrelation(
        [FromQuery] string? correlationId,
        [FromQuery] int limit = 500,
        CancellationToken cancellationToken = default)
    {
        logStream.Append("Information", "GET /operational/audit-trail", $"Audit trail requested for correlation: {correlationId}");

        try
        {
            IQueryable<AuditLog> query = dbContext.AuditLogs;

            // If correlationId provided, filter by it; otherwise return all recent logs
            if (!string.IsNullOrWhiteSpace(correlationId))
            {
                query = query.Where(a => a.CorrelationId == correlationId);
            }

            var auditLogs = await query
                .OrderByDescending(a => a.ExecutedAtUtc)
                .Take(limit)
                .Select(a => new AuditLogDto
                {
                    Id = a.Id,
                    AnomalyId = a.AnomalyId,
                    TriagedEventId = a.TriagedEventId,
                    PartnerId = a.PartnerId,
                    CorrelationId = a.CorrelationId,
                    EventType = a.EventType,
                    Action = a.Action,
                    InitialState = a.InitialState,
                    FinalState = a.FinalState,
                    LlmPromptSent = a.LlmPromptSent,
                    LlmResponseReceived = a.LlmResponseReceived,
                    Reasoning = a.Reasoning,
                    ToolName = a.ToolName,
                    ToolInput = a.ToolInput,
                    ToolOutput = a.ToolOutput,
                    Success = a.Success,
                    ErrorMessage = a.ErrorMessage,
                    ExecutedAtUtc = a.ExecutedAtUtc,
                    CreatedAtUtc = a.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

            return Ok(auditLogs);
        }
        catch (Exception ex)
        {
            logStream.Append("Error", "GET /operational/audit-trail", $"Failed to retrieve audit trail: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to retrieve audit trail" });
        }
    }
}

public sealed class MarkResolvedRequest
{
    public string? Outcome { get; set; }
}
