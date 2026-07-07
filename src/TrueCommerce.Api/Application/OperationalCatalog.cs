namespace TrueCommerce.Api.Application;

public sealed class OperationalCatalog
{
    private readonly List<PartnerProfile> _partners;
    private readonly List<OperationalEventRecord> _events;
    private readonly List<AnomalySummary> _anomalies;

    private OperationalCatalog(
        List<PartnerProfile> partners,
        List<OperationalEventRecord> events,
        List<AnomalySummary> anomalies)
    {
        _partners = partners;
        _events = events;
        _anomalies = anomalies;
    }

    public IReadOnlyList<PartnerProfile> Partners => _partners;
    public IReadOnlyList<OperationalEventRecord> Events => _events;
    public IReadOnlyList<AnomalySummary> Anomalies => _anomalies;

    public static OperationalCatalog Create()
    {
        var partnerOne = new PartnerProfile
        {
            Id = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            PartnerCode = "TP1001",
            PartnerName = "Walmart",
            PartnerTier = "Tier1",
            SourceSystem = "EDI Gateway",
            IsActive = true,
            ExpectedCadence = "Daily",
            LastSuccessfulSyncUtc = DateTimeOffset.Parse("2026-07-06T13:00:00Z")
        };

        var partnerTwo = new PartnerProfile
        {
            Id = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
            PartnerCode = "TP2002",
            PartnerName = "Amazon",
            PartnerTier = "Tier2",
            SourceSystem = "ERP Connector",
            IsActive = true,
            ExpectedCadence = "Hourly",
            LastSuccessfulSyncUtc = DateTimeOffset.Parse("2026-07-07T13:30:00Z")
        };

        var eventOne = new OperationalEventRecord
        {
            Id = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE001"),
            PartnerId = partnerOne.Id,
            CorrelationId = "SYNC-20260707-001",
            SourceSystem = "EDI Gateway",
            SourceFormat = "X12",
            EventType = "997Missing",
            ExternalReference = "PO-10492",
            ObservedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:00Z"),
            ReceivedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:10Z"),
            RawPayload = "ISA*00*...",
            NormalizedSummary = "Expected 997 acknowledgement not observed within SLA window.",
            Severity = 4,
            Classification = "MissingAcknowledgement"
        };

        var eventTwo = new OperationalEventRecord
        {
            Id = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E002"),
            PartnerId = partnerTwo.Id,
            CorrelationId = "SYNC-20260707-002",
            SourceSystem = "ERP Connector",
            SourceFormat = "JSON",
            EventType = "Timeout",
            ExternalReference = "INV-5512",
            ObservedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:00Z"),
            ReceivedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:05Z"),
            RawPayload = "{ \"status\": \"timeout\" }",
            NormalizedSummary = "Outbound invoice sync retried after connector timeout.",
            Severity = 3,
            Classification = "ConnectorTimeout"
        };

        var anomalyOne = new AnomalySummary
        {
            Id = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102"),
            PartnerId = partnerOne.Id,
            Title = "Missing acknowledgement",
            Status = "Open",
            Severity = 4,
            DetectedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:00Z"),
            Summary = "EDI 850 received but expected EDI 997 acknowledgement is missing."
        };

        var anomalyTwo = new AnomalySummary
        {
            Id = Guid.Parse("A5AE4C07-90F3-4710-AC70-70FE713A8D03"),
            PartnerId = partnerTwo.Id,
            Title = "Connector timeout",
            Status = "Investigating",
            Severity = 3,
            DetectedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:00Z"),
            Summary = "ERP connector reported repeated timeout during outbound invoice update."
        };

        return new OperationalCatalog(
            [partnerOne, partnerTwo],
            [eventOne, eventTwo],
            [anomalyOne, anomalyTwo]);
    }

    public EventsTriageResponse Triage(EventsTriageRequest request)
    {
        var eventType = request.Events.FirstOrDefault()?.EventType ?? "Unknown";
        var classification = eventType.Contains("997", StringComparison.OrdinalIgnoreCase)
            ? "MissingAcknowledgement"
            : "ConnectorTimeout";

        return new EventsTriageResponse
        {
            CorrelationId = request.CorrelationId,
            PartnerId = request.PartnerId,
            Classification = classification,
            Severity = classification == "MissingAcknowledgement" ? 4 : 3,
            Remediation = classification == "MissingAcknowledgement"
                ? "Check partner acknowledgements and gateway delivery status."
                : "Retry the connector and inspect source system health.",
            AiStatus = "Succeeded",
            FallbackReason = null,
            NormalizedEvents =
            [
                new NormalizedEvent
                {
                    EventType = eventType,
                    SourceFormat = request.SourceFormat,
                    NormalizedSummary = "Normalized operational event captured from the current request."
                }
            ]
        };
    }

    public AnomalyResolutionResponse Resolve(AnomalyResolutionRequest request)
    {
        return new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            FinalStatus = "Escalated",
            ActionsTaken =
            [
                "Health check reviewed",
                "Sync history reviewed",
                "Ticket opened"
            ],
            ToolsInvoked =
            [
                "check_partner_health",
                "check_sync_history",
                "open_internal_ticket"
            ],
            ReasoningSummary = "Tier-1 partner missing expected sync. Health check showed endpoint degradation. Ticket opened and human escalation requested.",
            EscalationFlag = true,
            Confidence = 0.91m
        };
    }
}
