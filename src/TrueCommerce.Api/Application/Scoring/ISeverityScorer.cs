namespace TrueCommerce.Api.Application.Scoring;

public interface ISeverityScorer
{
    int Score(ErrorCategory category, PartnerTier partnerTier, IReadOnlyCollection<TriageEventItem> events, BusinessContext context);

    decimal Confidence(ErrorCategory category, PartnerTier partnerTier, int severity, int eventCount);
}
