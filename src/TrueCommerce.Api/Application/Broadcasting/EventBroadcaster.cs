using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Application.Broadcasting;

public interface IEventBroadcaster
{
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    void SetEventIntervalMs(int intervalMs);
    int GetEventCount();
    bool IsRunning { get; }
}

public sealed class EventBroadcaster : IEventBroadcaster, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OperationalCatalog _catalog;
    private readonly SystemLogStream _logStream;
    private readonly IHttpClientFactory _httpClientFactory;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _broadcastTask;
    private int _eventIntervalMs = 2000;
    private int _eventCount;

    public bool IsRunning { get; private set; }

    private static readonly string[] EventTypes = new[]
    {
        "997Missing",
        "DelayedSync",
        "ConnectorTimeout",
        "AuthenticationFailure",
        "InvalidSchema",
        "DuplicatePayload",
        "MissingAcknowledgement",
        "DataQualityIssue",
    };

    private static readonly string[] SourceSystems = new[] { "EDI", "API", "ERP" };
    private static readonly string[] SourceFormats = new[] { "X12", "JSON", "XML" };

    // Classifications that trigger resolution at severity 3
    private static readonly HashSet<string> SeverityThreeClassifications = new()
    {
        "997Missing",
        "AuthFailure",
        "AuthenticationFailure",
        "ConnectorTimeout",
        "Timeout"
    };

    public EventBroadcaster(
        IServiceScopeFactory scopeFactory,
        OperationalCatalog catalog,
        SystemLogStream logStream,
        IHttpClientFactory httpClientFactory)
    {
        _scopeFactory = scopeFactory;
        _catalog = catalog;
        _logStream = logStream;
        _httpClientFactory = httpClientFactory;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (IsRunning)
            return;

        IsRunning = true;
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _logStream.Append("Information", "EventBroadcaster", "Started");

        _broadcastTask = BroadcastEventsAsync(_cancellationTokenSource.Token);
        await Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!IsRunning)
            return;

        IsRunning = false;
        _cancellationTokenSource?.Cancel();

        if (_broadcastTask is not null)
        {
            try
            {
                await _broadcastTask;
            }
            catch (OperationCanceledException)
            {
                // Expected when stopping
            }
        }

        _logStream.Append("Information", "EventBroadcaster", "Stopped");
    }

    public void SetEventIntervalMs(int intervalMs)
    {
        _eventIntervalMs = Math.Max(100, intervalMs);
        _logStream.Append("Information", "EventBroadcaster", $"Interval set to {_eventIntervalMs}ms");
    }

    public int GetEventCount()
    {
        return _eventCount;
    }

    private async Task BroadcastEventsAsync(CancellationToken cancellationToken)
    {
        var random = new Random();

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var pipelineStopwatch = Stopwatch.StartNew();
                var partner = _catalog.Partners[random.Next(_catalog.Partners.Count)];
                var eventType = EventTypes[random.Next(EventTypes.Length)];
                var sourceSystem = SourceSystems[random.Next(SourceSystems.Length)];
                var sourceFormat = SourceFormats[random.Next(SourceFormats.Length)];
                var correlationId = $"SYN-{Guid.NewGuid():N}";

                var request = new EventsTriageRequest
                {
                    PartnerId = partner.Id,
                    CorrelationId = correlationId,
                    SourceSystem = sourceSystem,
                    SourceFormat = sourceFormat,
                    ObservedAtUtc = DateTimeOffset.UtcNow,
                    Events = new List<TriageEventItem>
                    {
                        new()
                        {
                            EventType = eventType,
                            ExternalReference = $"REF-{random.Next(100000):D5}",
                            RawPayload = $"Synthetic event: {eventType}"
                        }
                    }
                };

                // Step 1: Triage via HTTP
                EventsTriageResponse? triageResponse = null;
                try
                {
                    triageResponse = await CallTriageEndpointAsync(request, cancellationToken);
                    _eventCount++;
                }
                catch (Exception ex)
                {
                    _logStream.Append("Error", "EventBroadcaster", $"Triage call failed: {ex.Message}");
                    await Task.Delay(1000, cancellationToken);
                    continue;
                }

                if (triageResponse is null)
                {
                    _logStream.Append("Warning", "EventBroadcaster", "Triage returned null response");
                    await Task.Delay(1000, cancellationToken);
                    continue;
                }

                _logStream.Append(
                    "Information",
                    "EventBroadcaster",
                    $"Triage completed for event {_eventCount}: {eventType} from {partner.PartnerName} " +
                    $"[{triageResponse.Classification}] Severity: {triageResponse.Severity}");

                // Step 2: Save triaged event result to database
                var triagedEventId = await SaveTriagedEventAsync(partner.Id, correlationId, triageResponse, cancellationToken);

                // Step 4: Check if anomaly should be created and resolved
                if (ShouldCreateAnomaly(triageResponse))
                {
                    _logStream.Append(
                        "Information",
                        "EventBroadcaster",
                        $"High-severity event detected (Severity: {triageResponse.Severity}, Classification: {triageResponse.Classification}). " +
                        $"Creating anomaly and triggering resolution...");

                    try
                    {
                        var anomalyId = await CreateAnomalyAsync(partner.Id, triagedEventId, triageResponse, cancellationToken);

                        if (anomalyId != Guid.Empty)
                        {
                            // Step 5: Resolve via HTTP
                            await CallResolutionEndpointAsync(anomalyId, partner.Id, triageResponse, cancellationToken);
                            _logStream.Append(
                                "Information",
                                "EventBroadcaster",
                                $"Resolution completed for anomaly {anomalyId}");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logStream.Append("Error", "EventBroadcaster", $"Anomaly/resolution flow failed: {ex.Message}");
                    }
                }

                pipelineStopwatch.Stop();
                _logStream.Append(
                    "Information",
                    "EventBroadcaster",
                    $"Complete pipeline executed in {pipelineStopwatch.ElapsedMilliseconds}ms for correlation {correlationId}");

                await Task.Delay(_eventIntervalMs, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logStream.Append("Error", "EventBroadcaster", $"Unhandled error in broadcast loop: {ex.Message}");
                await Task.Delay(1000, cancellationToken);
            }
        }
    }

    private async Task<EventsTriageResponse?> CallTriageEndpointAsync(
        EventsTriageRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient("TrueCommerceApi");
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync("/events/triage", content, cancellationToken);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
            var triageResponse = JsonSerializer.Deserialize<EventsTriageResponse>(responseJson);

            return triageResponse;
        }
        catch (HttpRequestException ex)
        {
            _logStream.Append("Error", "EventBroadcaster", $"HTTP error calling triage endpoint: {ex.Message}");
            throw;
        }
        catch (JsonException ex)
        {
            _logStream.Append("Error", "EventBroadcaster", $"JSON deserialization error in triage response: {ex.Message}");
            throw;
        }
    }

    private async Task CallResolutionEndpointAsync(
        Guid anomalyId,
        Guid partnerId,
        EventsTriageResponse triageResponse,
        CancellationToken cancellationToken)
    {
        try
        {
            // Build the alert's contextual metadata from the partner profile rather than placeholders
            var partnerProfile = _catalog.FindPartner(partnerId);
            var hoursSinceLastSync = partnerProfile is null
                ? (double?)null
                : (DateTimeOffset.UtcNow - partnerProfile.LastSuccessfulSyncUtc).TotalHours;

            var businessContext = new BusinessContext
            {
                PartnerTier = partnerProfile?.PartnerTier ?? "Tier3",
                DocumentType = "PO",
                ExpectedCadence = partnerProfile?.ExpectedCadence ?? "Daily",
                HistoricalSyncPatterns = partnerProfile is null
                    ? string.Empty
                    : $"Expected {partnerProfile.ExpectedCadence} syncs; last successful sync {hoursSinceLastSync:F0}h ago",
                LastKnownStatus = partnerProfile is null
                    ? string.Empty
                    : (partnerProfile.IsActive ? "Active" : "Inactive")
            };

            var request = new AnomalyResolutionRequest
            {
                AnomalyId = anomalyId,
                PartnerId = partnerId,
                TriageResult = triageResponse,
                BusinessContext = businessContext,
                OperatorInstructions = null
            };

            var httpClient = _httpClientFactory.CreateClient("TrueCommerceApi");
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync("/anomalies/resolve", content, cancellationToken);
            response.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            _logStream.Append("Error", "EventBroadcaster", $"HTTP error calling resolution endpoint: {ex.Message}");
            throw;
        }
        catch (JsonException ex)
        {
            _logStream.Append("Error", "EventBroadcaster", $"JSON serialization error in resolution request: {ex.Message}");
            throw;
        }
    }

    private async Task<Guid> SaveTriagedEventAsync(
        Guid partnerId,
        string correlationId,
        EventsTriageResponse triageResponse,
        CancellationToken cancellationToken)
    {
        try
        {
            using (var scope = _scopeFactory.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();

                // Find the canonical event for this correlation
                var canonicalEvent = await dbContext.CanonicalEvents
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.CorrelationId == correlationId, cancellationToken);

                // Create triaged event record
                var triagedEvent = new TriagedEvent
                {
                    Id = Guid.NewGuid(),
                    CanonicalEventId = canonicalEvent?.Id,
                    PartnerId = partnerId,
                    CorrelationId = correlationId,
                    ErrorCategory = triageResponse.Classification,
                    Severity = triageResponse.Severity,
                    RemediationHint = triageResponse.Remediation,
                    FallbackUsed = false,
                    ModelName = triageResponse.ModelName,
                    ModelVersion = triageResponse.ModelVersion,
                    Confidence = triageResponse.Confidence,
                    Summary = triageResponse.Classification,
                    EvidenceJson = "{}"
                };

                dbContext.TriagedEvents.Add(triagedEvent);
                await dbContext.SaveChangesAsync(cancellationToken);

                _logStream.Append("Information", "EventBroadcaster", $"Triaged event persisted: {triagedEvent.Id}");
                return triagedEvent.Id;
            }
        }
        catch (Exception ex)
        {
            _logStream.Append("Error", "EventBroadcaster", $"Failed to save triaged event: {ex.Message}");
            return Guid.Empty;
        }
    }

    private async Task<Guid> CreateAnomalyAsync(
        Guid partnerId,
        Guid triagedEventId,
        EventsTriageResponse triageResponse,
        CancellationToken cancellationToken)
    {
        try
        {
            // Validate triaged event ID
            if (triagedEventId == Guid.Empty)
            {
                _logStream.Append("Warning", "EventBroadcaster", "Invalid triaged event ID for anomaly creation");
                return Guid.Empty;
            }

            using (var scope = _scopeFactory.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();

                // Fetch triaged event to get correlation ID
                var triagedEvent = await dbContext.TriagedEvents
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == triagedEventId, cancellationToken);

                if (triagedEvent is null)
                {
                    _logStream.Append("Warning", "EventBroadcaster", $"Triaged event not found: {triagedEventId}");
                    return Guid.Empty;
                }

                // Create anomaly
                var anomaly = new Anomaly
                {
                    Id = Guid.NewGuid(),
                    PartnerId = partnerId,
                    TriagedEventId = triagedEventId,
                    CorrelationId = triagedEvent.CorrelationId,
                    AnomalyType = triageResponse.Classification,
                    Title = $"{triageResponse.Classification} - Severity {triageResponse.Severity}",
                    Description = triageResponse.Remediation,
                    Severity = triageResponse.Severity,
                    Status = "Open",
                    DetectedAtUtc = DateTimeOffset.UtcNow,
                    LastObservedAtUtc = DateTimeOffset.UtcNow,
                    TargetDueAtUtc = DateTimeOffset.UtcNow.AddHours(1),
                    CreatedAtUtc = DateTimeOffset.UtcNow,
                    UpdatedAtUtc = DateTimeOffset.UtcNow
                };

                dbContext.Anomalies.Add(anomaly);
                await dbContext.SaveChangesAsync(cancellationToken);

                _logStream.Append("Information", "EventBroadcaster", $"Anomaly created: {anomaly.Id}");
                return anomaly.Id;
            }
        }
        catch (Exception ex)
        {
            _logStream.Append("Error", "EventBroadcaster", $"Failed to create anomaly: {ex.Message}");
            return Guid.Empty;
        }
    }

    private static bool ShouldCreateAnomaly(EventsTriageResponse triageResponse)
    {
        // Always trigger for severity 4-5
        if (triageResponse.Severity >= 4)
            return true;

        // Trigger for severity 3 with specific classifications
        if (triageResponse.Severity == 3 && ShouldTriggerResolutionAtSeverity3(triageResponse.Classification))
            return true;

        return false;
    }

    private static bool ShouldTriggerResolutionAtSeverity3(string classification)
    {
        return SeverityThreeClassifications.Contains(classification);
    }

    public void Dispose()
    {
        _cancellationTokenSource?.Dispose();
    }
}
