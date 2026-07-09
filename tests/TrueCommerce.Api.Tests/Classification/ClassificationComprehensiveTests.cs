using System;
using System.Collections.Generic;
using FluentAssertions;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Classification;
using Xunit;

namespace TrueCommerce.Api.Tests.Classification;

public class ClassificationComprehensiveTests
{
    private readonly IErrorClassifier _classifier = new ErrorClassifier();

    #region Category Pattern Matching Tests

    [Theory]
    [InlineData("503 Service Unavailable")]
    [InlineData("gateway timeout")]
    [InlineData("upstream server down")]
    [InlineData("service unreachable")]
    [InlineData("network unreachable")]
    public void Classify_WithUpstreamOutagePatterns_ReturnsCorrectCategory(string payload)
    {
        var request = CreateRequest(payload, "UpstreamError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.UpstreamOutage);
    }

    [Theory]
    [InlineData("401 Unauthorized")]
    [InlineData("authentication failed")]
    [InlineData("invalid credentials")]
    [InlineData("access denied")]
    [InlineData("permission denied")]
    public void Classify_WithAuthenticationFailurePatterns_ReturnsCorrectCategory(string payload)
    {
        var request = CreateRequest(payload, "AuthError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.AuthenticationFailure);
    }

    [Theory]
    [InlineData("XSD validation failed")]
    [InlineData("invalid schema")]
    [InlineData("schema violation")]
    [InlineData("document structure invalid")]
    [InlineData("xml parsing error")]
    public void Classify_WithSchemaValidationPatterns_ReturnsInvalidSchema(string payload)
    {
        var request = CreateRequest(payload, "ValidationError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.InvalidSchema);
    }

    [Theory]
    [InlineData("mapping transformation failed")]
    [InlineData("transformation error")]
    [InlineData("field mapping failed")]
    [InlineData("conversion error")]
    [InlineData("data transformation failed")]
    public void Classify_WithMappingFailurePatterns_ReturnsMappingFailure(string payload)
    {
        var request = CreateRequest(payload, "MappingError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.MappingFailure);
    }

    [Theory]
    [InlineData("timeout after 30s")]
    [InlineData("request timeout")]
    [InlineData("connection timeout")]
    [InlineData("read timeout")]
    [InlineData("timed out")]
    public void Classify_WithTimeoutPatterns_ReturnsConnectorTimeout(string payload)
    {
        var request = CreateRequest(payload, "TimeoutError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.ConnectorTimeout);
    }

    [Theory]
    [InlineData("997 acknowledgement expected")]
    [InlineData("997 missing")]
    [InlineData("ack not received")]
    [InlineData("acknowledgement missing")]
    [InlineData("no 997 received")]
    public void Classify_WithAcknowledgementPatterns_ReturnsMissingAcknowledgement(string payload)
    {
        var request = CreateRequest(payload, "AckError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.MissingAcknowledgement);
    }

    [Theory]
    [InlineData("duplicate detected")]
    [InlineData("duplicate payload")]
    [InlineData("duplicate submission")]
    [InlineData("already processed")]
    [InlineData("duplicate entry")]
    public void Classify_WithDuplicatePatterns_ReturnsDuplicatePayload(string payload)
    {
        var request = CreateRequest(payload, "DuplicateError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.DuplicatePayload);
    }

    [Theory]
    [InlineData("missing field: invoice_number")]
    [InlineData("required field null")]
    [InlineData("data quality issue")]
    [InlineData("invalid data format")]
    [InlineData("missing required data")]
    public void Classify_WithDataQualityPatterns_ReturnsDataQualityIssue(string payload)
    {
        var request = CreateRequest(payload, "DataError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.DataQualityIssue);
    }

    [Theory]
    [InlineData("partner inactive")]
    [InlineData("partner disabled")]
    [InlineData("partner paused")]
    [InlineData("partner profile inactive")]
    [InlineData("account suspended")]
    public void Classify_WithPartnerInactivePatterns_ReturnsPartnerInactive(string payload)
    {
        var request = CreateRequest(payload, "PartnerError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.PartnerInactive);
    }

    [Theory]
    [InlineData("rate limit exceeded")]
    [InlineData("429 too many requests")]
    [InlineData("throttled")]
    [InlineData("quota exceeded")]
    [InlineData("too many requests")]
    public void Classify_WithRateLimitPatterns_ReturnsRateLimited(string payload)
    {
        var request = CreateRequest(payload, "ThrottleError");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.RateLimited);
    }

    #endregion

    #region Edge Cases and Null Handling Tests

    [Fact]
    public void Classify_WithNullEventList_ReturnsUnknown()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = null
        };

        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.Unknown);
    }

    [Fact]
    public void Classify_WithEmptyPayload_ReturnsUnknown()
    {
        var request = CreateRequest(string.Empty, "Event");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.Unknown);
    }

    [Fact]
    public void Classify_WithNullPayload_ReturnsUnknown()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = [new TriageEventItem { EventType = "Error", ExternalReference = "REF", RawPayload = null }]
        };

        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.Unknown);
    }

    [Fact]
    public void Classify_WithWhitespaceOnlyPayload_ReturnsUnknown()
    {
        var request = CreateRequest("   \t\n   ", "Event");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.Unknown);
    }

    [Fact]
    public void Classify_WithVeryLongPayload_StillClassifies()
    {
        var longPayload = new string('a', 10000) + "503 Service Unavailable";
        var request = CreateRequest(longPayload, "Error");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.UpstreamOutage);
    }

    [Fact]
    public void Classify_WithMixedCaseKeywords_StillMatches()
    {
        var request = CreateRequest("503 SErViCe UnAvAiLaBlE", "Error");
        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.UpstreamOutage);
    }

    #endregion

    #region Multi-Event Prioritization Tests

    [Fact]
    public void Classify_WithMultipleConflictingEvents_SelectsHighestPriority()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "multi",
            SourceSystem = "MIXED",
            SourceFormat = "HYBRID",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem { EventType = "Minor", ExternalReference = "1", RawPayload = "rate limit" },
                new TriageEventItem { EventType = "Critical", ExternalReference = "2", RawPayload = "503 outage" },
                new TriageEventItem { EventType = "Medium", ExternalReference = "3", RawPayload = "timeout" }
            ]
        };

        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.UpstreamOutage); // Highest priority
    }

    [Fact]
    public void Classify_WithManyDuplicateEvents_IdentifiesAsDuplicate()
    {
        var events = new List<TriageEventItem>();
        for (int i = 0; i < 5; i++)
        {
            events.Add(new TriageEventItem
            {
                EventType = "Duplicate",
                ExternalReference = $"REF-{i}",
                RawPayload = "duplicate detected"
            });
        }

        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "dupes",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = events
        };

        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.DuplicatePayload);
    }

    #endregion

    #region Source Format and System Context Tests

    [Theory]
    [InlineData("EDI", "X12")]
    [InlineData("EDI", "EDIFACT")]
    [InlineData("API", "JSON")]
    [InlineData("ERP", "XML")]
    [InlineData("SFTP", "TEXT")]
    public void Classify_WithVariousSourceSystems_ConsistenlyClassifies(string sourceSystem, string format)
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = $"test-{sourceSystem}",
            SourceSystem = sourceSystem,
            SourceFormat = format,
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = [new TriageEventItem { EventType = "Error", ExternalReference = "REF", RawPayload = "503 timeout" }]
        };

        var result = _classifier.Classify(request);
        result.Should().Be(ErrorCategory.UpstreamOutage);
    }

    #endregion

    #region Describe Method Tests

    [Fact]
    public void Describe_WithAllCategories_ReturnsNonEmptyDescriptions()
    {
        var categories = Enum.GetValues<ErrorCategory>();
        foreach (var category in categories)
        {
            var description = _classifier.Describe(category);
            description.Should().NotBeNullOrEmpty($"Category {category} should have a description");
            description.Length.Should().BeGreaterThan(10);
        }
    }

    [Fact]
    public void Describe_WithUnknown_DescribesApproach()
    {
        var description = _classifier.Describe(ErrorCategory.Unknown);
        description.Should().ContainAny("unknown", "unclear", "fallback", "manual", "review");
    }

    #endregion

    #region Remediation Tests

    [Fact]
    public void GetRemediation_WithAllCategories_ReturnsActionableRemedies()
    {
        var categories = Enum.GetValues<ErrorCategory>();
        var actionableWords = new[] { "Check", "Retry", "Verify", "Review", "Rotate", "Validate", "Repair", "Back", "Contact", "Investigate", "Monitor" };

        foreach (var category in categories)
        {
            var remediation = _classifier.GetRemediation(category);
            remediation.Should().NotBeNullOrEmpty($"Category {category} should have remediation");
            remediation.Length.Should().BeGreaterThan(15);
            remediation.Should().ContainAny(actionableWords);
        }
    }

    [Fact]
    public void GetRemediation_ForAuthFailure_SuggestCredentialRotation()
    {
        var remediation = _classifier.GetRemediation(ErrorCategory.AuthenticationFailure);
        remediation.Should().ContainAny("credential", "rotate", "api key", "password");
    }

    [Fact]
    public void GetRemediation_ForOutage_SuggestWaitingOrEscalation()
    {
        var remediation = _classifier.GetRemediation(ErrorCategory.UpstreamOutage);
        remediation.Should().ContainAny("wait", "escalate", "monitor", "retry", "upstream");
    }

    #endregion

    #region Fallback Reason Tests

    [Fact]
    public void GetFallbackReason_WithKnownCategories_IndicatesDeterministic()
    {
        var knownCategories = new[]
        {
            ErrorCategory.AuthenticationFailure,
            ErrorCategory.UpstreamOutage,
            ErrorCategory.InvalidSchema
        };

        foreach (var category in knownCategories)
        {
            var reason = _classifier.GetFallbackReason(category);
            reason.Should().Contain("Deterministic");
        }
    }

    [Fact]
    public void GetFallbackReason_WithUnknown_IndicatesNoMatch()
    {
        var reason = _classifier.GetFallbackReason(ErrorCategory.Unknown);
        reason.Should().ContainAny("No rule", "No match", "no pattern", "No deterministic");
    }

    #endregion

    #region Consistency Tests

    [Fact]
    public void Classify_CalledMultipleTimes_ReturnsConsistentResults()
    {
        var request = CreateRequest("503 Service Unavailable", "Error");

        var result1 = _classifier.Classify(request);
        var result2 = _classifier.Classify(request);
        var result3 = _classifier.Classify(request);

        result1.Should().Be(result2);
        result2.Should().Be(result3);
    }

    [Fact]
    public void AllCategoriesHaveMappings_Describe_And_Remediation()
    {
        var categories = Enum.GetValues<ErrorCategory>();
        foreach (var category in categories)
        {
            var describe = _classifier.Describe(category);
            var remediation = _classifier.GetRemediation(category);
            var reason = _classifier.GetFallbackReason(category);

            describe.Should().NotBeNullOrEmpty();
            remediation.Should().NotBeNullOrEmpty();
            reason.Should().NotBeNullOrEmpty();
        }
    }

    #endregion

    private EventsTriageRequest CreateRequest(string payload, string eventType) =>
        new()
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = $"test-{Guid.NewGuid():N}",
            SourceSystem = "TEST",
            SourceFormat = "RAW",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = eventType,
                    ExternalReference = "REF-001",
                    RawPayload = payload
                }
            ]
        };
}
