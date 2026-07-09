using System;
using System.Collections.Generic;
using FluentAssertions;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Scoring;
using Xunit;

namespace TrueCommerce.Api.Tests.Classification;

public class ScoringComprehensiveTests
{
    private readonly ISeverityScorer _scorer = new SeverityScorer();

    #region Critical Category Tests

    [Theory]
    [InlineData(PartnerTier.Tier1)]
    [InlineData(PartnerTier.Tier2)]
    [InlineData(PartnerTier.Tier3)]
    public void Score_WithUpstreamOutageAllTiers_ReturnsHighestScores(PartnerTier tier)
    {
        var events = new[] { new TriageEventItem { EventType = "Outage", ExternalReference = "REF", RawPayload = "Outage" } };
        var context = new BusinessContext { PartnerTier = tier.ToString(), DocumentType = "X12", ExpectedCadence = "Daily" };

        var score = _scorer.Score(ErrorCategory.UpstreamOutage, tier, events, context);

        score.Should().BeGreaterThan(8); // Critical events should have high scores
        score.Should().BeLessThanOrEqualTo(10);
    }

    [Theory]
    [InlineData(PartnerTier.Tier1)]
    [InlineData(PartnerTier.Tier2)]
    [InlineData(PartnerTier.Tier3)]
    public void Score_WithAuthFailureAllTiers_ReturnsHighScores(PartnerTier tier)
    {
        var events = new[] { new TriageEventItem { EventType = "Auth", ExternalReference = "REF", RawPayload = "Auth Failed" } };
        var context = new BusinessContext { PartnerTier = tier.ToString(), DocumentType = "JSON", ExpectedCadence = "Hourly" };

        var score = _scorer.Score(ErrorCategory.AuthenticationFailure, tier, events, context);

        score.Should().BeGreaterThan(7);
        score.Should().BeLessThanOrEqualTo(10);
    }

    #endregion

    #region Partner Tier Differentiation Tests

    [Fact]
    public void Score_Tier1HigherThanTier2_ForSameCategoryAndEvents()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        var tier1Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier1, events, context);
        var tier2Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);
        var tier3Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier3, events, context);

        tier1Score.Should().BeGreaterThan(tier2Score);
        tier2Score.Should().BeGreaterThan(tier3Score);
    }

    [Theory]
    [InlineData(ErrorCategory.UpstreamOutage)]
    [InlineData(ErrorCategory.AuthenticationFailure)]
    [InlineData(ErrorCategory.ConnectorTimeout)]
    [InlineData(ErrorCategory.MissingAcknowledgement)]
    public void Score_AllCriticalCategoriesShowTierGradation(ErrorCategory category)
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        var tier1 = _scorer.Score(category, PartnerTier.Tier1, events, context);
        var tier2 = _scorer.Score(category, PartnerTier.Tier2, events, context);
        var tier3 = _scorer.Score(category, PartnerTier.Tier3, events, context);

        tier1.Should().BeGreaterThanOrEqualTo(tier2);
        tier2.Should().BeGreaterThanOrEqualTo(tier3);
    }

    #endregion

    #region Event Count Impact Tests

    [Fact]
    public void Score_MoreEventsShouldIncreaseScore()
    {
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };

        var oneEvent = new[] { new TriageEventItem { EventType = "Error", ExternalReference = "REF", RawPayload = "Error" } };
        var threeEvents = new[]
        {
            new TriageEventItem { EventType = "Error", ExternalReference = "REF1", RawPayload = "Error" },
            new TriageEventItem { EventType = "Error", ExternalReference = "REF2", RawPayload = "Error" },
            new TriageEventItem { EventType = "Error", ExternalReference = "REF3", RawPayload = "Error" }
        };
        var fiveEvents = new[]
        {
            new TriageEventItem { EventType = "Error", ExternalReference = "REF1", RawPayload = "Error" },
            new TriageEventItem { EventType = "Error", ExternalReference = "REF2", RawPayload = "Error" },
            new TriageEventItem { EventType = "Error", ExternalReference = "REF3", RawPayload = "Error" },
            new TriageEventItem { EventType = "Error", ExternalReference = "REF4", RawPayload = "Error" },
            new TriageEventItem { EventType = "Error", ExternalReference = "REF5", RawPayload = "Error" }
        };

        var score1 = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, oneEvent, context);
        var score3 = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, threeEvents, context);
        var score5 = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, fiveEvents, context);

        score3.Should().BeGreaterThanOrEqualTo(score1);
        score5.Should().BeGreaterThanOrEqualTo(score3);
    }

    [Fact]
    public void Score_TenEventsVsSingleEvent_ShowsNotableIncrease()
    {
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };

        var singleEvent = new[] { new TriageEventItem { EventType = "Error", ExternalReference = "REF", RawPayload = "Error" } };
        var tenEvents = new List<TriageEventItem>();
        for (int i = 0; i < 10; i++)
        {
            tenEvents.Add(new TriageEventItem { EventType = "Error", ExternalReference = $"REF-{i}", RawPayload = "Error" });
        }

        var singleScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, singleEvent, context);
        var tenScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, tenEvents.ToArray(), context);

        tenScore.Should().BeGreaterThan(singleScore);
    }

    #endregion

    #region Cadence Impact Tests

    [Fact]
    public void Score_DailyHigherThanWeekly_ForSameCategoryAndEvents()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };

        var dailyContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };
        var weeklyContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Weekly" };

        var dailyScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, dailyContext);
        var weeklyScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, weeklyContext);

        dailyScore.Should().BeGreaterThanOrEqualTo(weeklyScore);
    }

    [Theory]
    [InlineData("Hourly", "Daily")]
    [InlineData("Daily", "Weekly")]
    [InlineData("Weekly", "Monthly")]
    public void Score_MoreFrequentCadenceHigherScore(string moreFrequent, string lessFrequent)
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };

        var frequentContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = moreFrequent };
        var infrequentContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = lessFrequent };

        var frequentScore = _scorer.Score(ErrorCategory.DelayedSync, PartnerTier.Tier2, events, frequentContext);
        var infrequentScore = _scorer.Score(ErrorCategory.DelayedSync, PartnerTier.Tier2, events, infrequentContext);

        frequentScore.Should().BeGreaterThanOrEqualTo(infrequentScore);
    }

    #endregion

    #region Document Type Impact Tests

    [Fact]
    public void Score_X12DocumentTypeGetsMissingAckBoost()
    {
        var events = new[] { new TriageEventItem { EventType = "997Missing", ExternalReference = "REF", RawPayload = "Missing" } };

        var x12Context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };
        var jsonContext = new BusinessContext { PartnerTier = "Tier2", DocumentType = "JSON", ExpectedCadence = "Daily" };

        var x12Score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, x12Context);
        var jsonScore = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, jsonContext);

        x12Score.Should().BeGreaterThan(jsonScore);
    }

    [Theory]
    [InlineData("X12")]
    [InlineData("X12_997")]
    public void Score_EDIDocumentTypesScoreSimilarly(string docType)
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = docType, ExpectedCadence = "Daily" };

        var score = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);

        score.Should().BeGreaterThan(5);
    }

    #endregion

    #region Boundary Tests

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void Score_AlwaysWithinValidRange(int severity)
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        foreach (var category in Enum.GetValues<ErrorCategory>())
        {
            foreach (var tier in Enum.GetValues<PartnerTier>())
            {
                var score = _scorer.Score(category, tier, events, context);

                score.Should().BeGreaterThanOrEqualTo(1, $"Score for {category} and {tier} should be >= 1");
                score.Should().BeLessThanOrEqualTo(10, $"Score for {category} and {tier} should be <= 10");
            }
        }
    }

    [Fact]
    public void Score_WithSingleEvent_CanScore()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };

        var score = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, events, context);

        score.Should().BeInRange(1, 10);
    }

    [Fact]
    public void Score_WithManyEvents_CanScore()
    {
        var events = new List<TriageEventItem>();
        for (int i = 0; i < 100; i++)
        {
            events.Add(new TriageEventItem { EventType = "Error", ExternalReference = $"REF-{i}", RawPayload = "Error" });
        }
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };

        var score = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, events.ToArray(), context);

        score.Should().BeInRange(1, 10);
    }

    #endregion

    #region Confidence Scoring Tests

    [Fact]
    public void Confidence_UpstreamOutageTier1_VeryHighConfidence()
    {
        var confidence = _scorer.Confidence(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, 10, 5);

        confidence.Should().BeGreaterThan(0.90m);
        confidence.Should().BeLessThanOrEqualTo(0.99m);
    }

    [Fact]
    public void Confidence_AuthFailure_AlwaysHighConfidence()
    {
        var confidence1 = _scorer.Confidence(ErrorCategory.AuthenticationFailure, PartnerTier.Tier1, 2, 1);
        var confidence2 = _scorer.Confidence(ErrorCategory.AuthenticationFailure, PartnerTier.Tier3, 9, 10);

        confidence1.Should().BeGreaterThan(0.80m);
        confidence2.Should().BeGreaterThan(0.80m);
    }

    [Fact]
    public void Confidence_UnknownCategory_LowestConfidence()
    {
        var unknownConfidence = _scorer.Confidence(ErrorCategory.Unknown, PartnerTier.Tier2, 5, 1);
        var knownConfidence = _scorer.Confidence(ErrorCategory.AuthenticationFailure, PartnerTier.Tier2, 5, 1);

        unknownConfidence.Should().BeLessThan(knownConfidence);
    }

    [Fact]
    public void Confidence_MoreEventsIncreasesConfidence()
    {
        var oneEvent = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 1);
        var fiveEvents = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 5);
        var tenEvents = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 10);

        fiveEvents.Should().BeGreaterThan(oneEvent);
        tenEvents.Should().BeGreaterThan(fiveEvents);
    }

    [Fact]
    public void Confidence_HigherSeverityIncreasesConfidence()
    {
        var lowSeverity = _scorer.Confidence(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, 2, 1);
        var mediumSeverity = _scorer.Confidence(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, 5, 1);
        var highSeverity = _scorer.Confidence(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, 9, 1);

        mediumSeverity.Should().BeGreaterThan(lowSeverity);
        highSeverity.Should().BeGreaterThan(mediumSeverity);
    }

    [Fact]
    public void Confidence_Tier1HigherThanTier2_HigherThanTier3()
    {
        var tier1 = _scorer.Confidence(ErrorCategory.DelayedSync, PartnerTier.Tier1, 5, 2);
        var tier2 = _scorer.Confidence(ErrorCategory.DelayedSync, PartnerTier.Tier2, 5, 2);
        var tier3 = _scorer.Confidence(ErrorCategory.DelayedSync, PartnerTier.Tier3, 5, 2);

        tier1.Should().BeGreaterThan(tier2);
        tier2.Should().BeGreaterThan(tier3);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 5)]
    [InlineData(5, 1)]
    [InlineData(10, 10)]
    public void Confidence_AlwaysWithinValidRange(int severity, int eventCount)
    {
        foreach (var category in Enum.GetValues<ErrorCategory>())
        {
            foreach (var tier in Enum.GetValues<PartnerTier>())
            {
                var confidence = _scorer.Confidence(category, tier, severity, eventCount);

                confidence.Should().BeGreaterThanOrEqualTo(0.50m, $"Confidence for {category} and {tier} should be >= 0.5");
                confidence.Should().BeLessThanOrEqualTo(0.99m, $"Confidence for {category} and {tier} should be <= 0.99");
            }
        }
    }

    #endregion

    #region Edge Case Tests

    [Fact]
    public void Score_WithEmptyEventArray_StillScores()
    {
        var events = Array.Empty<TriageEventItem>();
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };

        var score = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, events, context);

        score.Should().BeInRange(1, 10);
    }

    [Fact]
    public void Score_WithNullContext_HandlesGracefully()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };

        var score = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, events, null);

        score.Should().BeInRange(1, 10);
    }

    [Fact]
    public void Confidence_WithZeroEventCount_StillCalculates()
    {
        var confidence = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 0);

        confidence.Should().BeInRange(0.50m, 0.99m);
    }

    [Fact]
    public void Confidence_WithLargeEventCount_StillCalculates()
    {
        var confidence = _scorer.Confidence(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, 5, 1000);

        confidence.Should().BeInRange(0.50m, 0.99m);
    }

    #endregion

    #region Category Specific Tests

    [Theory]
    [InlineData(ErrorCategory.UpstreamOutage)]
    [InlineData(ErrorCategory.AuthenticationFailure)]
    [InlineData(ErrorCategory.RateLimited)]
    public void Score_CriticalCategories_AlwaysHigh(ErrorCategory category)
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier3", DocumentType = "JSON", ExpectedCadence = "Monthly" };

        var score = _scorer.Score(category, PartnerTier.Tier3, events, context);

        score.Should().BeGreaterThan(4); // Even for Tier3, critical issues score higher
    }

    [Fact]
    public void Score_MinorCategories_VariableByContext()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };

        var tier1Context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };
        var tier3Context = new BusinessContext { PartnerTier = "Tier3", DocumentType = "X12", ExpectedCadence = "Monthly" };

        var tier1Score = _scorer.Score(ErrorCategory.PartnerInactive, PartnerTier.Tier1, events, tier1Context);
        var tier3Score = _scorer.Score(ErrorCategory.PartnerInactive, PartnerTier.Tier3, events, tier3Context);

        tier1Score.Should().BeGreaterThanOrEqualTo(tier3Score);
    }

    #endregion

    #region Integration Tests

    [Fact]
    public void Score_And_Confidence_CorrelateCorrectly()
    {
        var events = new[] { new TriageEventItem { EventType = "Critical", ExternalReference = "REF", RawPayload = "Critical" } };
        var context = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" };

        var severity = _scorer.Score(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, events, context);
        var confidence = _scorer.Confidence(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, severity, events.Length);

        severity.Should().BeGreaterThanOrEqualTo(8);
        confidence.Should().BeGreaterThan(0.85m);
    }

    [Fact]
    public void Scoring_ConsistentAcrossMultipleCalls()
    {
        var events = new[] { new TriageEventItem { EventType = "Test", ExternalReference = "REF", RawPayload = "Test" } };
        var context = new BusinessContext { PartnerTier = "Tier2", DocumentType = "X12", ExpectedCadence = "Daily" };

        var score1 = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);
        var score2 = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);
        var score3 = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);

        score1.Should().Be(score2);
        score2.Should().Be(score3);
    }

    #endregion
}
