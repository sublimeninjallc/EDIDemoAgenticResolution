namespace TrueCommerce.Api.Application.Scoring;

public sealed class SeverityScorer : ISeverityScorer
{
    private static readonly IReadOnlyDictionary<ErrorCategory, int> BaseSeverity = new Dictionary<ErrorCategory, int>
    {
        [ErrorCategory.MissingAcknowledgement] = 4,
        [ErrorCategory.DelayedSync] = 5,
        [ErrorCategory.MappingFailure] = 6,
        [ErrorCategory.ConnectorTimeout] = 3,
        [ErrorCategory.AuthenticationFailure] = 7,
        [ErrorCategory.InvalidSchema] = 8,
        [ErrorCategory.UpstreamOutage] = 9,
        [ErrorCategory.DuplicatePayload] = 4,
        [ErrorCategory.DataQualityIssue] = 5,
        [ErrorCategory.PartnerInactive] = 2,
        [ErrorCategory.RateLimited] = 4,
        [ErrorCategory.Unknown] = 2
    };

    public int Score(ErrorCategory category, PartnerTier partnerTier, IReadOnlyCollection<TriageEventItem> events, BusinessContext context)
    {
        var severity = BaseSeverity[category];
        severity += partnerTier switch
        {
            PartnerTier.Tier1 => 2,
            PartnerTier.Tier2 => 1,
            _ => 0
        };

        severity += Math.Min(Math.Max(events.Count - 1, 0), 2);

        if (context.ExpectedCadence.Equals("Daily", StringComparison.OrdinalIgnoreCase) &&
            category is ErrorCategory.MissingAcknowledgement or ErrorCategory.DelayedSync or ErrorCategory.ConnectorTimeout)
        {
            severity += 1;
        }

        if (!string.IsNullOrEmpty(context.DocumentType) && context.DocumentType.Contains("997", StringComparison.OrdinalIgnoreCase))
        {
            severity += category == ErrorCategory.MissingAcknowledgement ? 1 : 0;
        }

        return Math.Clamp(severity, 1, 10);
    }

    public decimal Confidence(ErrorCategory category, PartnerTier partnerTier, int severity, int eventCount)
    {
        var confidence = category switch
        {
            ErrorCategory.UpstreamOutage => 0.92m,
            ErrorCategory.AuthenticationFailure => 0.91m,
            ErrorCategory.InvalidSchema => 0.94m,
            ErrorCategory.MappingFailure => 0.89m,
            ErrorCategory.ConnectorTimeout => 0.88m,
            ErrorCategory.MissingAcknowledgement => 0.93m,
            ErrorCategory.DelayedSync => 0.86m,
            ErrorCategory.DuplicatePayload => 0.84m,
            ErrorCategory.DataQualityIssue => 0.83m,
            ErrorCategory.PartnerInactive => 0.80m,
            ErrorCategory.RateLimited => 0.82m,
            _ => 0.72m
        };

        confidence += partnerTier switch
        {
            PartnerTier.Tier1 => 0.03m,
            PartnerTier.Tier2 => 0.02m,
            _ => 0m
        };

        confidence += eventCount > 1 ? 0.01m : 0m;
        confidence += severity >= 8 ? 0.01m : 0m;

        return Math.Clamp(confidence, 0.50m, 0.99m);
    }
}
