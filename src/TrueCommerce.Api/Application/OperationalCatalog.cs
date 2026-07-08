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

    public PartnerProfile? FindPartner(Guid partnerId) => _partners.FirstOrDefault(item => item.Id == partnerId);

    public OperationalEventRecord? FindEvent(Guid eventId) => _events.FirstOrDefault(item => item.Id == eventId);

    public AnomalySummary? FindAnomaly(Guid anomalyId) => _anomalies.FirstOrDefault(item => item.Id == anomalyId);

    public static OperationalCatalog Create()
    {
        var partnerOne = new PartnerProfile
        {
            Id = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            PartnerCode = "WMT",
            PartnerName = "Walmart",
            PartnerTier = "Tier1",
            SourceSystem = "EDI",
            IsActive = true,
            ExpectedCadence = "Daily",
            LastSuccessfulSyncUtc = DateTimeOffset.Parse("2026-07-06T13:00:00Z")
        };

        var partnerTwo = new PartnerProfile
        {
            Id = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
            PartnerCode = "AMZ",
            PartnerName = "Amazon",
            PartnerTier = "Tier2",
            SourceSystem = "API",
            IsActive = true,
            ExpectedCadence = "Hourly",
            LastSuccessfulSyncUtc = DateTimeOffset.Parse("2026-07-07T13:30:00Z")
        };

        // NO hardcoded events or anomalies - these are generated dynamically via:
        // 1. POST /admin/generate-events (creates RawEvents)
        // 2. POST /events/triage (creates TriagedEvents and Anomalies)
        // 3. POST /anomalies/resolve (processes Anomalies)

        return new OperationalCatalog(
            [partnerOne, partnerTwo],
            [],  // Events loaded from database at request time
            []); // Anomalies loaded from database at request time
    }
}
