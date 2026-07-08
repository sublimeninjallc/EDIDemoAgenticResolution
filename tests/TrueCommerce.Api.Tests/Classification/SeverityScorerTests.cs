using System;
using System.Collections.Generic;
using FluentAssertions;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Scoring;
using Xunit;

namespace TrueCommerce.Api.Tests.Classification;

public class SeverityScorerTests
{
    private readonly ISeverityScorer _scorer = new SeverityScorer();

    #region Severity Scoring Tests

    [Fact]
    public void Score_CriticalCategoryTier1_ReturnsHighSeverity()
    {
        var events = new[] { new TriageEventItem { EventType = "OutageEvent", ExternalReference = "REF-001", RawPayload = "Outage" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        var score = _scorer.Score(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, events, context);

        score.Should().BeGreaterThanOrEqualTo(9);
        score.Should().BeLessThanOrEqualTo(10);
    }

    [Fact]
    public void Score_ModerateCategoryTier2_ReturnsModerateScore()
    {
        var events = new[] { new TriageEventItem { EventType = "Delay", ExternalReference = "REF-002", RawPayload = "Delayed" } };
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "JSON", ExpectedCadence = "Hourly" };

        var score = _scorer.Score(ErrorCategory.DelayedSync, PartnerTier.Tier2, events, context);

        score.Should().BeGreaterThanOrEqualTo(5);
        score.Should().BeLessThanOrEqualTo(8);
    }

    [Fact]
    public void Score_MinorCategoryTier3_ReturnsLowSeverity()
    {
        var events = new[] { new TriageEventItem { EventType = "Minor", ExternalReference = "REF-003", RawPayload = "Minor" } };
        var context = new BusinessContext { PartnerTier = "Tier3", DocumentType = "XML", ExpectedCadence = "Weekly" };

        var score = _scorer.Score(ErrorCategory.PartnerInactive, PartnerTier.Tier3, events, context);

        score.Should().BeGreaterThanOrEqualTo(1);
        score.Should().BeLessThanOrEqualTo(3);
    }

    [Fact]
    public void Score_MultipleEvents_IncreasesSeverity()
    {
        var singleEvent = new[] { new TriageEventItem { EventType = "Timeout", ExternalReference = "REF-004", RawPayload = "Timeout" } };
        var multipleEvents = new[]
        {
            new TriageEventItem { EventType = "Timeout", ExternalReference = "REF-004", RawPayload = "Timeout" },
            new TriageEventItem { EventType = "Timeout", ExternalReference = "REF-005", RawPayload = "Timeout" },
            new TriageEventItem { EventType = "Timeout", ExternalReference = "REF-006", RawPayload = "Timeout" }
        };
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "JSON", ExpectedCadence = "Daily" };

        var singleScore = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, singleEvent, context);
        var multiScore = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, multipleEvents, context);

        multiScore.Should().BeGreaterThan(singleScore);
    }

    [Fact]
    public void Score_Tier1PartnerBonus_AppliesCorrectly()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF-007", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        var tier1Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier1, events, context);
        var tier2Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);
        var tier3Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier3, events, context);

        tier1Score.Should().BeGreaterThan(tier2Score);
        tier2Score.Should().BeGreaterThan(tier3Score);
    }

    [Fact]
    public void Score_AlwaysWithin1To10Range()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF-008", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        foreach (var category in Enum.GetValues<ErrorCategory>())
        {
            var score = _scorer.Score(category, PartnerTier.Tier1, events, context);

            score.Should().BeGreaterThanOrEqualTo(1);
            score.Should().BeLessThanOrEqualTo(10);
        }
    }

    [Fact]
    public void Score_DailyExpectedCadenceIncreasesSeverity()
    {
        var events = new[] { new TriageEventItem { EventType = "Missing997", ExternalReference = "REF-009", RawPayload = "Missing" } };

        var dailyContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };
        var hourlyContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Hourly" };

        var dailyScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, dailyContext);
        var hourlyScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, hourlyContext);

        dailyScore.Should().BeGreaterThanOrEqualTo(hourlyScore);
    }

    [Fact]
    public void Score_997DocumentTypeBoost_AppliesForMissingAck()
    {
        var events = new[] { new TriageEventItem { EventType = "997Missing", ExternalReference = "REF-010", RawPayload = "Missing" } };
        var context997 = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12_997", ExpectedCadence = "Daily" };
        var contextOther = new BusinessContext { PartnerTier = "Tier2", DocumentType = "JSON", ExpectedCadence = "Daily" };

        var score997 = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context997);
        var scoreOther = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, contextOther);

        score997.Should().BeGreaterThan(scoreOther);
    }

    #endregion

    #region Confidence Scoring Tests

    [Fact]
    public void Confidence_HighSeverityHighConfidence_UpstreamOutage()
    {
        var confidence = _scorer.Confidence(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, 9, 1);

        confidence.Should().BeGreaterThan(0.90m);
        confidence.Should().BeLessThanOrEqualTo(0.99m);
    }

    [Fact]
    public void Confidence_AuthenticationFailure_AlwaysHighConfidence()
    {
        var confidence = _scorer.Confidence(ErrorCategory.AuthenticationFailure, PartnerTier.Tier3, 2, 1);

        confidence.Should().BeGreaterThan(0.85m);
    }

    [Fact]
    public void Confidence_UnknownCategory_LowestConfidence()
    {
        var confidenceUnknown = _scorer.Confidence(ErrorCategory.Unknown, PartnerTier.Tier3, 5, 1);
        var confidenceOutage = _scorer.Confidence(ErrorCategory.UpstreamOutage, PartnerTier.Tier3, 5, 1);

        confidenceUnknown.Should().BeLessThan(confidenceOutage);
    }

    [Fact]
    public void Confidence_AlwaysWithin050To099Range()
    {
        foreach (var category in Enum.GetValues<ErrorCategory>())
        {
            foreach (var tier in Enum.GetValues<PartnerTier>())
            {
                var confidence = _scorer.Confidence(category, tier, 5, 2);

                confidence.Should().BeGreaterThanOrEqualTo(0.50m);
                confidence.Should().BeLessThanOrEqualTo(0.99m);
            }
        }
    }

    [Fact]
    public void Confidence_MultipleEventsIncreasesConfidence()
    {
        var single = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 1);
        var multiple = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 5);

        multiple.Should().BeGreaterThan(single);
    }

    [Fact]
    public void Confidence_HighSeverityIncreasesConfidence()
    {
        var lowSeverity = _scorer.Confidence(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, 2, 1);
        var highSeverity = _scorer.Confidence(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, 8, 1);

        highSeverity.Should().BeGreaterThan(lowSeverity);
    }

    [Fact]
    public void Confidence_Tier1PartnerBonus_AppliesCorrectly()
    {
        var tier1 = _scorer.Confidence(ErrorCategory.DelayedSync, PartnerTier.Tier1, 5, 2);
        var tier2 = _scorer.Confidence(ErrorCategory.DelayedSync, PartnerTier.Tier2, 5, 2);
        var tier3 = _scorer.Confidence(ErrorCategory.DelayedSync, PartnerTier.Tier3, 5, 2);

        tier1.Should().BeGreaterThan(tier2);
        tier2.Should().BeGreaterThan(tier3);
    }

    #endregion

    #region Integration Tests

    [Fact]
    public void Score_And_Confidence_CorrelateCorrectly()
    {
        var events = new[] { new TriageEventItem { EventType = "Critical", ExternalReference = "REF-011", RawPayload = "Critical" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        var severity = _scorer.Score(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, events, context);
        var confidence = _scorer.Confidence(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, severity, events.Length);

        // High severity should correlate with high confidence
        severity.Should().BeGreaterThanOrEqualTo(9);
        confidence.Should().BeGreaterThan(0.90m);
    }

    #endregion
}
