namespace TrueCommerce.Api.Application.DTOs;

public sealed class DashboardStatsDto
{
    public int TotalEvents { get; set; }
    public int PendingEvents { get; set; }
    public int TriagedEvents { get; set; }
    public int TotalAnomalies { get; set; }
    public int OpenAnomalies { get; set; }
    public int ResolvedAnomalies { get; set; }
    public int EscalatedAnomalies { get; set; }
    public decimal SuccessRatePercent { get; set; }
    public decimal EscalationRatePercent { get; set; }
    public int AverageResolutionTimeMinutes { get; set; }
    public DateTimeOffset LastRefreshUtc { get; set; }
    public List<PartnerStatsDto> PartnerBreakdown { get; set; } = new();
}

public sealed class PartnerStatsDto
{
    public Guid PartnerId { get; set; }
    public string PartnerName { get; set; } = string.Empty;
    public int EventsGenerated { get; set; }
    public int AnomaliesCreated { get; set; }
    public int AnomaliesResolved { get; set; }
    public decimal SuccessRatePercent { get; set; }
    public int AverageResolutionTimeMinutes { get; set; }
}
