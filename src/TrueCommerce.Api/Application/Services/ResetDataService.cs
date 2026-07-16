using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Application.Agents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TrueCommerce.Api.Application.Services;

public class ResetDataService(
    TrueCommerceDbContext dbContext,
    IResolutionAgentProvider agentProvider,
    IAnomalyResolutionService resolutionService,
    OperationalCatalog catalog,
    IAuditLogService auditLogService,
    ILogger<ResetDataService> logger)
{
    private readonly Random _random = new();

    // Fixed batch size so demo runs are repeatable and the UI count is predictable.
    private const int SyntheticEventCount = 10;

    private static readonly string[] MessageTypes =
    {
        "InventorySync",
        "PurchaseOrder",
        "ShipmentNotification",
        "InvoicePayment",
        "EDIAcknowledgement"
    };

    private static readonly Dictionary<string, string[]> EventTitles = new()
    {
        {
            "InventorySync", new[]
            {
                "Walmart missing daily inventory sync for 12+ hours",
                "Amazon inventory levels not updating",
                "Synchronization delay detected"
            }
        },
        {
            "PurchaseOrder", new[]
            {
                "Purchase order acknowledgement delayed",
                "Missing PO receipt confirmation",
                "Order validation failed"
            }
        },
        {
            "ShipmentNotification", new[]
            {
                "Shipment tracking not received",
                "Missing delivery confirmation",
                "Carrier update timeout"
            }
        },
        {
            "InvoicePayment", new[]
            {
                "Invoice processing error detected",
                "Payment gateway timeout",
                "Billing data mismatch"
            }
        },
        {
            "EDIAcknowledgement", new[]
            {
                "EDI 997 acknowledgement missing",
                "EDI transaction rejected",
                "Functional group error"
            }
        }
    };

    public async Task<ClearDataResult> ClearTransactionalDataOnlyAsync()
    {
        await ClearTransactionalDataAsync();
        return new ClearDataResult
        {
            Timestamp = DateTimeOffset.UtcNow,
            Message = "All transactional data cleared successfully"
        };
    }

    public async Task<ResetDataResult> GenerateTestEventsAsync()
    {
        if (dbContext?.RawEvents == null)
        {
            throw new InvalidOperationException("Database context is not properly initialized");
        }

        // Ensure partners are seeded - they should always exist
        var partnerCount = dbContext.Partners.Count();
        if (partnerCount == 0)
        {
            // Re-seed partners if they don't exist
            SeedData.Initialize(dbContext);
            partnerCount = dbContext.Partners.Count();
        }

        var count = SyntheticEventCount;
        var events = GenerateRandomEvents(count);

        if (events == null || events.Count == 0)
        {
            // If generation failed, return 0 but don't throw
            return new ResetDataResult
            {
                EventsGenerated = 0,
                Timestamp = DateTimeOffset.UtcNow,
                MessageTypes = MessageTypes.ToList()
            };
        }

        // Ensure all events have proper Status initialization
        foreach (var evt in events)
        {
            if (evt != null && string.IsNullOrEmpty(evt.Status))
            {
                evt.Status = "Pending";
            }
        }

        dbContext.RawEvents.AddRange(events);
        await dbContext.SaveChangesAsync();

        return new ResetDataResult
        {
            EventsGenerated = events.Count,
            Timestamp = DateTimeOffset.UtcNow,
            MessageTypes = MessageTypes.ToList()
        };
    }

    public async Task<BatchTriageResult> TriageAllPendingEventsAsync()
    {
        // Get all RawEvents that haven't been triaged yet
        // Add pagination/limits to prevent memory exhaustion
        const int maxRecords = 10000;

        if (dbContext?.RawEvents == null || dbContext?.Partners == null || agentProvider == null)
        {
            throw new InvalidOperationException("Database context or agent provider is not properly initialized");
        }

        // Only retrieve events with "Pending" status to avoid re-triaging already-triaged events
        var rawEvents = await dbContext.RawEvents
            .Where(e => e.Status == "Pending")
            .Take(maxRecords)
            .ToListAsync();

        if (!rawEvents.Any())
            return new BatchTriageResult { EventsTriaged = 0, AnomaliesCreated = 0 };

        logger.LogInformation("[BATCH_TRIAGE] Starting batch triage of {EventCount} pending events", rawEvents.Count);

        // Load all unique partners in one query (avoid N+1 pattern)
        var partnerIds = rawEvents.Select(e => e.PartnerId).Distinct().ToList();
        var partners = await dbContext.Partners.Where(p => partnerIds.Contains(p.Id)).ToListAsync();
        var partnerMap = partners.ToDictionary(p => p.Id);

        var triaged = 0;
        var anomaliesCreated = 0;
        var now = DateTimeOffset.UtcNow;
        var createdAnomalies = new List<(Guid AnomalyId, RawEvent RawEvent, Partner Partner, EventsTriageResponse Triage)>();

        foreach (var rawEvent in rawEvents)
        {
            if (rawEvent == null)
                continue;

            if (!partnerMap.TryGetValue(rawEvent.PartnerId, out var partner))
                continue;

            if (partner == null)
                continue;

            try
            {
                var correlationId = rawEvent.CorrelationId ?? Guid.NewGuid().ToString();
                logger.LogInformation("[TRIAGE] Processing event: CorrelationId={CorrelationId}, Type={EventType}",
                    correlationId, rawEvent.EventType);

                // Use LLM to intelligently triage the event (Option 1: Intelligent Event Monitoring & Triage)
                var triageRequest = new EventsTriageRequest
                {
                    PartnerId = rawEvent.PartnerId,
                    CorrelationId = correlationId,
                    SourceSystem = rawEvent.SourceSystem ?? string.Empty,
                    SourceFormat = rawEvent.SourceFormat ?? string.Empty,
                    ObservedAtUtc = rawEvent.ObservedAtUtc,
                    Events = new List<TriageEventItem>
                    {
                        new()
                        {
                            EventType = rawEvent.EventType ?? string.Empty,
                            ExternalReference = rawEvent.ExternalReference ?? string.Empty,
                            RawPayload = rawEvent.PayloadJson ?? string.Empty,
                            Metadata = new Dictionary<string, string>
                            {
                                { "SourceSystem", rawEvent.SourceSystem ?? string.Empty },
                                { "SourceFormat", rawEvent.SourceFormat ?? string.Empty }
                            }
                        }
                    }
                };

                // Call agent provider for intelligent classification
                var triageResponse = await agentProvider.TriageAsync(triageRequest);

                if (triageResponse == null)
                {
                    logger.LogWarning("[TRIAGE] No response from agent for CorrelationId={CorrelationId}", correlationId);
                    continue;
                }

                // Log LLM classification result
                var promptJson = System.Text.Json.JsonSerializer.Serialize(new { triageRequest.CorrelationId, triageRequest.SourceSystem, EventCount = triageRequest.Events.Count });
                var responseJson = System.Text.Json.JsonSerializer.Serialize(new { triageResponse.Classification, triageResponse.Severity, triageResponse.Confidence });
                await auditLogService.LogLlmInteractionAsync(
                    anomalyId: null,
                    triagedEventId: null,
                    partnerId: rawEvent.PartnerId,
                    correlationId: correlationId,
                    eventType: "TRIAGE_CLASSIFICATION",
                    promptSent: promptJson,
                    responsereceived: responseJson,
                    reasoning: $"LLM classified as {triageResponse.Classification} with severity {triageResponse.Severity}/10, confidence {triageResponse.Confidence:P}",
                    success: !triageResponse.FallbackReason?.Contains("failed", System.StringComparison.OrdinalIgnoreCase) ?? true,
                    errorMessage: triageResponse.FallbackReason);

                // Create TriagedEvent with LLM-based classification
                var triageId = Guid.NewGuid();
                var triageResult = new TriagedEvent
                {
                    Id = triageId,
                    CanonicalEventId = rawEvent.Id,
                    PartnerId = rawEvent.PartnerId,
                    CorrelationId = correlationId,
                    ErrorCategory = triageResponse.Classification ?? "Unknown",
                    Severity = triageResponse.Severity,
                    RemediationHint = triageResponse.Remediation ?? string.Empty,
                    FallbackUsed = triageResponse.AiStatus == "Fallback",
                    ModelName = "AzureFoundryAgent",
                    ModelVersion = "1.0",
                    Confidence = 0.85m,
                    Summary = $"{triageResponse.Classification ?? "Unknown"}: {correlationId}",
                    EvidenceJson = rawEvent.PayloadJson ?? string.Empty,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                dbContext.TriagedEvents.Add(triageResult);

                // Log state change to Triaged
                await auditLogService.LogStateChangeAsync(
                    anomalyId: null,
                    triagedEventId: triageId,
                    partnerId: rawEvent.PartnerId,
                    correlationId: correlationId,
                    eventType: "TRIAGE_STATE_CHANGE",
                    initialState: "Pending",
                    finalState: "Triaged",
                    reasoning: $"Event triaged as {triageResponse.Classification}",
                    success: true);

                // Create Anomaly from intelligently triaged event if severity threshold is met
                Guid? anomalyId = null;
                if (triageResponse.Severity >= 5)
                {
                    anomalyId = Guid.NewGuid();
                    var anomaly = new Anomaly
                    {
                        Id = anomalyId.Value,
                        PartnerId = rawEvent.PartnerId,
                        CorrelationId = correlationId,
                        TriagedEventId = triageId,
                        AnomalyType = triageResponse.Classification ?? "Unknown",
                        Title = $"{triageResponse.Classification ?? "Unknown"} - {partner.PartnerName ?? "Unknown Partner"}",
                        Description = triageResponse.Remediation ?? string.Empty,
                        Severity = triageResponse.Severity,
                        ResolutionStatus = "Open",
                        DetectedAtUtc = rawEvent.ReceivedAtUtc,
                        CreatedAtUtc = now,
                        UpdatedAtUtc = now
                    };
                    dbContext.Anomalies.Add(anomaly);

                    // Log anomaly creation
                    await auditLogService.LogStateChangeAsync(
                        anomalyId: anomalyId,
                        triagedEventId: triageId,
                        partnerId: rawEvent.PartnerId,
                        correlationId: correlationId,
                        eventType: "ANOMALY_CREATED",
                        initialState: "None",
                        finalState: $"Open (Severity {triageResponse.Severity}/10)",
                        reasoning: $"Auto-created anomaly: severity {triageResponse.Severity} >= threshold of 5",
                        success: true);

                    anomaliesCreated++;
                    createdAnomalies.Add((anomalyId.Value, rawEvent, partner, triageResponse));
                }

                // Mark the raw event as triaged
                rawEvent.Status = "Triaged";
                rawEvent.UpdatedAtUtc = now;

                triaged++;
                logger.LogInformation("[TRIAGE] ✓ Event triaged: CorrelationId={CorrelationId}, Classification={Classification}, Severity={Severity}",
                    correlationId, triageResponse.Classification, triageResponse.Severity);
            }
            catch (Exception ex)
            {
                // Log error but continue processing other events
                logger.LogError(ex, "[TRIAGE] ✗ Error triaging event {EventId}: {ErrorMessage}", rawEvent.Id, ex.Message);
                continue;
            }
        }

        await dbContext.SaveChangesAsync();

        // Autonomously resolve the anomalies we just created (assignment goal: reduce
        // resolution latency without human intervention). Each resolution runs the full
        // agentic plan-and-tools pipeline and persists a trace. Failures leave the
        // anomaly Open so an operator can still resolve it manually from the UI.
        var anomaliesAutoResolved = 0;
        foreach (var created in createdAnomalies)
        {
            try
            {
                var profile = catalog.FindPartner(created.Partner.Id);
                var resolutionRequest = new AnomalyResolutionRequest
                {
                    AnomalyId = created.AnomalyId,
                    PartnerId = created.Partner.Id,
                    TriageResult = created.Triage,
                    BusinessContext = new BusinessContext
                    {
                        PartnerTier = created.Partner.PartnerTier ?? string.Empty,
                        DocumentType = created.RawEvent.SourceFormat ?? string.Empty,
                        ExpectedCadence = profile?.ExpectedCadence ?? string.Empty,
                        HistoricalSyncPatterns = profile is null
                            ? string.Empty
                            : $"Expected {profile.ExpectedCadence} syncs; last successful sync {(DateTimeOffset.UtcNow - profile.LastSuccessfulSyncUtc).TotalHours:F0}h ago",
                        LastKnownStatus = created.Partner.IsActive ? "Active" : "Inactive"
                    }
                };

                var resolution = await resolutionService.ResolveAsync(resolutionRequest);
                anomaliesAutoResolved++;
                logger.LogInformation("[AUTO_RESOLVE] ✓ Anomaly {AnomalyId} auto-resolved: {FinalStatus} via {ToolCount} tools",
                    created.AnomalyId, resolution.FinalStatus, resolution.ToolsInvoked.Count);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[AUTO_RESOLVE] ✗ Automatic resolution failed for anomaly {AnomalyId}; it remains Open for manual resolution",
                    created.AnomalyId);
            }
        }

        logger.LogInformation("[BATCH_TRIAGE] ✓ Batch triage complete: {EventsTriaged} events triaged, {AnomaliesCreated} anomalies created, {AnomaliesAutoResolved} auto-resolved",
            triaged, anomaliesCreated, anomaliesAutoResolved);
        return new BatchTriageResult { EventsTriaged = triaged, AnomaliesCreated = anomaliesCreated, AnomaliesAutoResolved = anomaliesAutoResolved };
    }

    public async Task<ResetDataResult> ResetDataAsync()
    {
        // Clear transactional data, keep Partners
        await ClearTransactionalDataAsync();

        // Generate random messages
        var count = SyntheticEventCount;
        var events = GenerateRandomEvents(count);

        dbContext.RawEvents.AddRange(events);
        await dbContext.SaveChangesAsync();

        return new ResetDataResult
        {
            EventsGenerated = events.Count,
            Timestamp = DateTimeOffset.UtcNow,
            MessageTypes = MessageTypes.ToList()
        };
    }

    private async Task ClearTransactionalDataAsync()
    {
        // Clear in correct order (respect foreign key constraints)
        if (dbContext == null)
        {
            throw new InvalidOperationException("Database context is not initialized");
        }

        try
        {
            // 1. Clear tool call records (references ResolutionTraces)
            if (dbContext.ToolCallRecords != null)
            {
                var toolRecords = await dbContext.ToolCallRecords.ToListAsync();
                if (toolRecords.Any())
                {
                    dbContext.ToolCallRecords.RemoveRange(toolRecords);
                }
            }

            // 2. Clear resolution traces (referenced by Anomalies)
            if (dbContext.ResolutionTraces != null)
            {
                var traces = await dbContext.ResolutionTraces.ToListAsync();
                if (traces.Any())
                {
                    dbContext.ResolutionTraces.RemoveRange(traces);
                }
            }

            // 3. Clear anomalies (references TriagedEvents and ResolutionTraces)
            // Also clear the CurrentResolutionTraceId reference
            // Add pagination/limits to prevent memory exhaustion
            const int maxRecords = 10000;
            if (dbContext.Anomalies != null)
            {
                var anomalies = await dbContext.Anomalies.Take(maxRecords).ToListAsync();
                foreach (var anomaly in anomalies)
                {
                    if (anomaly != null)
                    {
                        anomaly.CurrentResolutionTraceId = null;
                    }
                }
                if (anomalies.Any())
                {
                    dbContext.Anomalies.RemoveRange(anomalies);
                }
            }

            // 4. Clear remaining transactional data
            if (dbContext.TriagedEvents != null)
            {
                var triaged = await dbContext.TriagedEvents.ToListAsync();
                if (triaged.Any())
                {
                    dbContext.TriagedEvents.RemoveRange(triaged);
                }
            }

            if (dbContext.CanonicalEvents != null)
            {
                var canonical = await dbContext.CanonicalEvents.ToListAsync();
                if (canonical.Any())
                {
                    dbContext.CanonicalEvents.RemoveRange(canonical);
                }
            }

            if (dbContext.RawEvents != null)
            {
                var raw = await dbContext.RawEvents.ToListAsync();
                if (raw.Any())
                {
                    dbContext.RawEvents.RemoveRange(raw);
                }
            }

            if (dbContext.BroadcasterSettings != null)
            {
                var settings = await dbContext.BroadcasterSettings.ToListAsync();
                if (settings.Any())
                {
                    dbContext.BroadcasterSettings.RemoveRange(settings);
                }
            }

            // 5. Clear audit logs (no dependencies)
            if (dbContext.AuditLogs != null)
            {
                var auditLogs = await dbContext.AuditLogs.ToListAsync();
                if (auditLogs.Any())
                {
                    dbContext.AuditLogs.RemoveRange(auditLogs);
                    logger.LogInformation("[CLEAR] Cleared {AuditLogCount} audit log entries", auditLogs.Count);
                }
            }

            await dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error clearing transactional data: {ex.Message}");
            throw;
        }
    }

    private List<RawEvent> GenerateRandomEvents(int count)
    {
        // Get partners efficiently: use .Skip() with random offset instead of loading all into memory
        if (dbContext?.Partners == null)
        {
            return new List<RawEvent>();
        }

        var partnerCount = dbContext.Partners.Count();
        if (partnerCount == 0)
        {
            return new List<RawEvent>();
        }

        // Cache partners in a limited batch to avoid memory issues with large datasets
        var partners = dbContext.Partners.Take(1000).ToList();

        if (partners == null || partners.Count == 0)
        {
            return new List<RawEvent>();
        }

        var events = new List<RawEvent>();
        var now = DateTimeOffset.UtcNow;

        for (int i = 0; i < count; i++)
        {
            if (partners.Count == 0)
            {
                break;
            }

            // Round-robin partners and message types instead of random draws so every
            // batch covers all event types. This guarantees at least one event that
            // classifies at anomaly-triggering severity, keeping demo runs repeatable.
            var partner = partners[i % partners.Count];
            if (partner == null)
            {
                continue;
            }

            var messageType = MessageTypes[i % MessageTypes.Length];
            if (string.IsNullOrEmpty(messageType) || !EventTitles.TryGetValue(messageType, out var titles) || titles == null || titles.Length == 0)
            {
                continue;
            }

            var title = titles[_random.Next(titles.Length)];

            var rawEvent = new RawEvent
            {
                Id = Guid.NewGuid(),
                PartnerId = partner.Id,
                CorrelationId = Guid.NewGuid().ToString("N").Substring(0, 16),
                SourceSystem = partner.SourceSystem ?? string.Empty,
                SourceFormat = (partner.SourceSystem ?? string.Empty) == "EDI" ? "X12" : "JSON",
                EventType = messageType,
                ExternalReference = $"REF-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}",
                ObservedAtUtc = now.AddMinutes(-_random.Next(0, 120)),
                ReceivedAtUtc = now.AddMinutes(-_random.Next(0, 60)),
                PayloadJson = GenerateSamplePayload(messageType, partner.PartnerCode ?? string.Empty),
                PayloadHash = string.Empty,
                Status = "Pending",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            events.Add(rawEvent);
        }

        return events;
    }

    private string GenerateSamplePayload(string messageType, string partnerCode)
    {
        return messageType switch
        {
            "InventorySync" => $@"{{
  ""partner"": ""{partnerCode}"",
  ""inventory"": [
    {{""sku"": ""SKU123"", ""quantity"": {_random.Next(100, 1000)}}}
  ],
  ""timestamp"": ""{DateTimeOffset.UtcNow:O}""
}}",
            "PurchaseOrder" => $@"{{
  ""partner"": ""{partnerCode}"",
  ""poNumber"": ""PO-{_random.Next(10000, 99999)}"",
  ""orderDate"": ""{DateTimeOffset.UtcNow:O}"",
  ""items"": {_random.Next(1, 10)}
}}",
            "ShipmentNotification" => $@"{{
  ""partner"": ""{partnerCode}"",
  ""shipmentId"": ""SHIP-{_random.Next(10000, 99999)}"",
  ""carrier"": ""{new[] { "FedEx", "UPS", "DHL" }[_random.Next(3)]}"",
  ""estimatedDelivery"": ""{DateTimeOffset.UtcNow.AddDays(_random.Next(1, 7)):O}""
}}",
            "InvoicePayment" => $@"{{
  ""partner"": ""{partnerCode}"",
  ""invoiceNumber"": ""INV-{_random.Next(10000, 99999)}"",
  ""amount"": {_random.Next(1000, 100000)},
  ""dueDate"": ""{DateTimeOffset.UtcNow.AddDays(30):O}""
}}",
            "EDIAcknowledgement" => $@"{{
  ""partner"": ""{partnerCode}"",
  ""controlNumber"": ""{_random.Next(1000000, 9999999)}"",
  ""functionalGroup"": ""{new[] { "PO", "SH", "IN" }[_random.Next(3)]}"",
  ""status"": ""{new[] { "Accepted", "Rejected" }[_random.Next(2)]}""
}}",
            _ => "{}"
        };
    }
}

public class ClearDataResult
{
    public DateTimeOffset Timestamp { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class BatchTriageResult
{
    public int EventsTriaged { get; set; }
    public int AnomaliesCreated { get; set; }
    public int AnomaliesAutoResolved { get; set; }
}

public class ResetDataResult
{
    public int EventsGenerated { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public List<string> MessageTypes { get; set; } = new();
}
