using Microsoft.AspNetCore.Mvc;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Services;

namespace TrueCommerce.Api.Controllers;

[ApiController]
[Route("")]
public sealed class OperationalController(
    OperationalCatalog catalog,
    IEventsTriageService triageService,
    IAnomalyResolutionService resolutionService,
    SystemLogStream logStream) : ControllerBase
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
    /// </summary>
    [HttpGet("operational/anomalies")]
    [ProducesResponseType(typeof(IReadOnlyList<AnomalySummary>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AnomalySummary>> GetAnomalies()
    {
        logStream.Append("Information", "GET /operational/anomalies", "Anomaly catalog requested.");
        return Ok(catalog.Anomalies);
    }

    /// <summary>
    /// Returns all operational event records in the current working set.
    /// </summary>
    [HttpGet("operational/events")]
    [ProducesResponseType(typeof(IReadOnlyList<OperationalEventRecord>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<OperationalEventRecord>> GetEvents()
    {
        logStream.Append("Information", "GET /operational/events", "Operational events requested.");
        return Ok(catalog.Events);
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
}
