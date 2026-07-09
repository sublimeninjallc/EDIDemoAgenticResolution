namespace TrueCommerce.Api.Application.Scoring;

public sealed class SeverityScorer : ISeverityScorer
{
    private static readonly IReadOnlyDictionary<ErrorCategory, int> BaseSeverity = new Dictionary<ErrorCategory, int>
    {
        [ErrorCategory.MissingAcknowledgement] = 5,
        [ErrorCategory.DelayedSync] = 6,
        [ErrorCategory.MappingFailure] = 7,
        [ErrorCategory.ConnectorTimeout] = 4,
        [ErrorCategory.AuthenticationFailure] = 8,
        [ErrorCategory.InvalidSchema] = 9,
        [ErrorCategory.UpstreamOutage] = 10,
        [ErrorCategory.DuplicatePayload] = 5,
        [ErrorCategory.DataQualityIssue] = 6,
        [ErrorCategory.PartnerInactive] = 3,
        [ErrorCategory.RateLimited] = 5,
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

        severity += Math.Min(Math.Max((events?.Count ?? 0) - 1, 0), 2);

        if (context != null)
        {
            if (context.ExpectedCadence.Equals("Daily", StringComparison.OrdinalIgnoreCase) &&
                category is ErrorCategory.MissingAcknowledgement or ErrorCategory.DelayedSync or ErrorCategory.ConnectorTimeout)
            {
                severity += 1;
            }

            if (context.ExpectedCadence.Equals("Hourly", StringComparison.OrdinalIgnoreCase) &&
                category is ErrorCategory.MissingAcknowledgement or ErrorCategory.DelayedSync or ErrorCategory.ConnectorTimeout)
            {
                severity += 2;
            }

            if (!string.IsNullOrEmpty(context.DocumentType) && context.DocumentType.Contains("X12", StringComparison.OrdinalIgnoreCase))
            {
                severity += category == ErrorCategory.MissingAcknowledgement ? 1 : 0;
            }
        }

        return Math.Clamp(severity, 1, 10);
    }

    public decimal Confidence(ErrorCategory category, PartnerTier partnerTier, int severity, int eventCount)
    {
        var confidence = category switch
        {
            ErrorCategory.UpstreamOutage => 0.88m,
            ErrorCategory.AuthenticationFailure => 0.87m,
            ErrorCategory.InvalidSchema => 0.90m,
            ErrorCategory.MappingFailure => 0.85m,
            ErrorCategory.ConnectorTimeout => 0.84m,
            ErrorCategory.MissingAcknowledgement => 0.89m,
            ErrorCategory.DelayedSync => 0.83m,
            ErrorCategory.DuplicatePayload => 0.81m,
            ErrorCategory.DataQualityIssue => 0.80m,
            ErrorCategory.PartnerInactive => 0.76m,
            ErrorCategory.RateLimited => 0.78m,
            _ => 0.68m
        };

        confidence += partnerTier switch
        {
            PartnerTier.Tier1 => 0.03m,
            PartnerTier.Tier2 => 0.02m,
            _ => 0m
        };

        // Scale event count impact - grows with event count
        confidence += Math.Min(eventCount * 0.003m, 0.06m);

        // Scale severity impact - grows continuously with severity
        confidence += Math.Min((severity - 1) * 0.003m, 0.06m);

        return Math.Clamp(confidence, 0.50m, 0.99m);
    }
}
