namespace TrueCommerce.Api.Application.DTOs;

/// <summary>
/// DTO for triage result history.
/// </summary>
public sealed class TriageHistoryDto
{
    public Guid Id { get; set; }
    public Guid PartnerId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string ErrorCategory { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string RemediationHint { get; set; } = string.Empty;
    public bool FallbackUsed { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public decimal Confidence { get; set; }
    public string Summary { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
