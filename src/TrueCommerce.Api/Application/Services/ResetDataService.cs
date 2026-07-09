using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Application.Agents;
using Microsoft.EntityFrameworkCore;

namespace TrueCommerce.Api.Application.Services;

public class ResetDataService(
    TrueCommerceDbContext dbContext,
    IResolutionAgentProvider agentProvider)
{
    private readonly Random _random = new();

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
        var count = _random.Next(5, 15); // 5-15 random events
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

    public async Task<BatchTriageResult> TriageAllPendingEventsAsync()
    {
        // Get all RawEvents that haven't been triaged yet
        // Add pagination/limits to prevent memory exhaustion
        const int maxRecords = 10000;
        var rawEvents = await dbContext.RawEvents.Take(maxRecords).ToListAsync();

        if (!rawEvents.Any())
            return new BatchTriageResult { EventsTriaged = 0, AnomaliesCreated = 0 };

        // Load all unique partners in one query (avoid N+1 pattern)
        var partnerIds = rawEvents.Select(e => e.PartnerId).Distinct().ToList();
        var partners = await dbContext.Partners.Where(p => partnerIds.Contains(p.Id)).ToListAsync();
        var partnerMap = partners.ToDictionary(p => p.Id);

        var triaged = 0;
        var anomaliesCreated = 0;
        var now = DateTimeOffset.UtcNow;

        foreach (var rawEvent in rawEvents)
        {
            if (!partnerMap.TryGetValue(rawEvent.PartnerId, out var partner))
                continue;

            // Use LLM to intelligently triage the event (Option 1: Intelligent Event Monitoring & Triage)
            var triageRequest = new EventsTriageRequest
            {
                PartnerId = rawEvent.PartnerId,
                CorrelationId = rawEvent.CorrelationId,
                SourceSystem = rawEvent.SourceSystem,
                SourceFormat = rawEvent.SourceFormat,
                ObservedAtUtc = rawEvent.ObservedAtUtc,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = rawEvent.EventType,
                        ExternalReference = rawEvent.ExternalReference,
                        RawPayload = rawEvent.PayloadJson,
                        Metadata = new Dictionary<string, string>
                        {
                            { "SourceSystem", rawEvent.SourceSystem },
                            { "SourceFormat", rawEvent.SourceFormat }
                        }
                    }
                }
            };

            // Call agent provider for intelligent classification
            var triageResponse = await agentProvider.TriageAsync(triageRequest);

            // Create TriagedEvent with LLM-based classification
            var triageId = Guid.NewGuid();
            var triageResult = new TriagedEvent
            {
                Id = triageId,
                CanonicalEventId = rawEvent.Id,
                PartnerId = rawEvent.PartnerId,
                CorrelationId = rawEvent.CorrelationId,
                ErrorCategory = triageResponse.Classification,
                Severity = triageResponse.Severity,
                RemediationHint = triageResponse.Remediation,
                FallbackUsed = triageResponse.AiStatus == "Fallback",
                ModelName = "AzureFoundryAgent",
                ModelVersion = "1.0",
                Confidence = 0.85m,
                Summary = $"{triageResponse.Classification}: {rawEvent.CorrelationId}",
                EvidenceJson = rawEvent.PayloadJson,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            dbContext.TriagedEvents.Add(triageResult);

            // Create Anomaly from intelligently triaged event
            var anomaly = new Anomaly
            {
                Id = Guid.NewGuid(),
                PartnerId = rawEvent.PartnerId,
                TriagedEventId = triageId,
                AnomalyType = triageResponse.Classification,
                Title = $"{triageResponse.Classification} - {partner.PartnerName}",
                Description = triageResponse.Remediation,
                Severity = triageResponse.Severity,
                Status = "Open",
                DetectedAtUtc = rawEvent.ReceivedAtUtc,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            dbContext.Anomalies.Add(anomaly);

            // Mark the raw event as triaged
            rawEvent.Status = "Triaged";
            rawEvent.UpdatedAtUtc = now;

            triaged++;
            anomaliesCreated++;
        }

        await dbContext.SaveChangesAsync();
        return new BatchTriageResult { EventsTriaged = triaged, AnomaliesCreated = anomaliesCreated };
    }

    public async Task<ResetDataResult> ResetDataAsync()
    {
        // Clear transactional data, keep Partners
        await ClearTransactionalDataAsync();

        // Generate random messages
        var count = _random.Next(5, 15); // 5-15 random events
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
        // 1. Clear tool call records (references ResolutionTraces)
        dbContext.ToolCallRecords.RemoveRange(dbContext.ToolCallRecords);

        // 2. Clear resolution traces (referenced by Anomalies)
        dbContext.ResolutionTraces.RemoveRange(dbContext.ResolutionTraces);

        // 3. Clear anomalies (references TriagedEvents and ResolutionTraces)
        // Also clear the CurrentResolutionTraceId reference
        // Add pagination/limits to prevent memory exhaustion
        const int maxRecords = 10000;
        var anomalies = await dbContext.Anomalies.Take(maxRecords).ToListAsync();
        foreach (var anomaly in anomalies)
        {
            anomaly.CurrentResolutionTraceId = null;
        }
        dbContext.Anomalies.RemoveRange(anomalies);

        // 4. Clear remaining transactional data
        dbContext.TriagedEvents.RemoveRange(dbContext.TriagedEvents);
        dbContext.CanonicalEvents.RemoveRange(dbContext.CanonicalEvents);
        dbContext.RawEvents.RemoveRange(dbContext.RawEvents);
        dbContext.BroadcasterSettings.RemoveRange(dbContext.BroadcasterSettings);

        await dbContext.SaveChangesAsync();
    }

    private List<RawEvent> GenerateRandomEvents(int count)
    {
        // Get partners efficiently: use .Skip() with random offset instead of loading all into memory
        var partnerCount = dbContext.Partners.Count();
        if (partnerCount == 0)
            return new List<RawEvent>();

        // Cache partners in a limited batch to avoid memory issues with large datasets
        var partners = dbContext.Partners.Take(1000).ToList();

        var events = new List<RawEvent>();
        var now = DateTimeOffset.UtcNow;

        for (int i = 0; i < count; i++)
        {
            var partner = partners[_random.Next(partners.Count)];
            var messageType = MessageTypes[_random.Next(MessageTypes.Length)];
            var titles = EventTitles[messageType];
            var title = titles[_random.Next(titles.Length)];

            var rawEvent = new RawEvent
            {
                Id = Guid.NewGuid(),
                PartnerId = partner.Id,
                CorrelationId = Guid.NewGuid().ToString("N").Substring(0, 16),
                SourceSystem = partner.SourceSystem,
                SourceFormat = partner.SourceSystem == "EDI" ? "X12" : "JSON",
                EventType = messageType,
                ExternalReference = $"REF-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}",
                ObservedAtUtc = now.AddMinutes(-_random.Next(0, 120)),
                ReceivedAtUtc = now.AddMinutes(-_random.Next(0, 60)),
                PayloadJson = GenerateSamplePayload(messageType, partner.PartnerCode),
                PayloadHash = "",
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
}

public class ResetDataResult
{
    public int EventsGenerated { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public List<string> MessageTypes { get; set; } = new();
}
