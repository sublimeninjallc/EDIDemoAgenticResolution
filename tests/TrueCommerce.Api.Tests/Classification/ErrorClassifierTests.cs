using System;
using FluentAssertions;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Classification;
using Xunit;

namespace TrueCommerce.Api.Tests.Classification;

public class ErrorClassifierTests
{
    private readonly IErrorClassifier _classifier = new ErrorClassifier();

    #region Classification Tests

    [Fact]
    public void Classify_WithUpstreamOutageKeyword_ReturnsUpstreamOutage()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-123",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "UpstreamUnavailable",
                    ExternalReference = "REF-001",
                    RawPayload = "503 Service Unavailable"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.UpstreamOutage);
    }

    [Fact]
    public void Classify_WithAuthenticationFailureKeyword_ReturnsAuthenticationFailure()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-124",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "ConnectorError",
                    ExternalReference = "REF-002",
                    RawPayload = "401 Unauthorized"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.AuthenticationFailure);
    }

    [Fact]
    public void Classify_WithSchemaValidationFailure_ReturnsInvalidSchema()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-125",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "ValidationError",
                    ExternalReference = "REF-003",
                    RawPayload = "XSD validation failed"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.InvalidSchema);
    }

    [Fact]
    public void Classify_WithMappingFailure_ReturnsMappingFailure()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-126",
            SourceSystem = "ERP",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "TransformationError",
                    ExternalReference = "REF-004",
                    RawPayload = "Mapping transformation failed"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.MappingFailure);
    }

    [Fact]
    public void Classify_WithConnectorTimeout_ReturnsConnectorTimeout()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-127",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "TimeoutError",
                    ExternalReference = "REF-005",
                    RawPayload = "Request timed out after 30s"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.ConnectorTimeout);
    }

    [Fact]
    public void Classify_WithMissingAcknowledgement997_ReturnsMissingAcknowledgement()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-128",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "997Missing",
                    ExternalReference = "REF-006",
                    RawPayload = "Expected EDI 997 acknowledgement not received"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.MissingAcknowledgement);
    }

    [Fact]
    public void Classify_WithDuplicatePayload_ReturnsDuplicatePayload()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-129",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "DuplicateDetected",
                    ExternalReference = "REF-007",
                    RawPayload = "Duplicate payload in replay queue"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.DuplicatePayload);
    }

    [Fact]
    public void Classify_WithDataQualityIssue_ReturnsDataQualityIssue()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-130",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "InvalidData",
                    ExternalReference = "REF-008",
                    RawPayload = "Missing field: invoice_number is null"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.DataQualityIssue);
    }

    [Fact]
    public void Classify_WithPartnerInactive_ReturnsPartnerInactive()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-131",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "PartnerDisabled",
                    ExternalReference = "REF-009",
                    RawPayload = "Partner profile is inactive or paused"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.PartnerInactive);
    }

    [Fact]
    public void Classify_WithRateLimited_ReturnsRateLimited()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-132",
            SourceSystem = "API",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "TooManyRequests",
                    ExternalReference = "REF-010",
                    RawPayload = "Rate limit exceeded: 429 Too Many Requests"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.RateLimited);
    }

    [Fact]
    public void Classify_WithUnknownEventType_ReturnsUnknown()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-133",
            SourceSystem = "UNKNOWN",
            SourceFormat = "RAW",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "SomeRandomEvent",
                    ExternalReference = "REF-011",
                    RawPayload = "Random data that doesn't match any pattern"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.Unknown);
    }

    [Fact]
    public void Classify_WithEmptyEventList_ReturnsUnknown()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-134",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = []
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.Unknown);
    }

    [Fact]
    public void Classify_WithMultipleEvents_SelectsHighestPriority()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "test-135",
            SourceSystem = "MIXED",
            SourceFormat = "HYBRID",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events =
            [
                new TriageEventItem
                {
                    EventType = "Timeout",
                    ExternalReference = "REF-012",
                    RawPayload = "Timeout error"
                },
                new TriageEventItem
                {
                    EventType = "OutageEvent",
                    ExternalReference = "REF-013",
                    RawPayload = "503 Service Unavailable"
                }
            ]
        };

        var result = _classifier.Classify(request);

        result.Should().Be(ErrorCategory.UpstreamOutage); // Higher priority than timeout
    }

    #endregion

    #region Description Tests

    [Theory]
    [InlineData(ErrorCategory.MissingAcknowledgement)]
    [InlineData(ErrorCategory.DelayedSync)]
    [InlineData(ErrorCategory.AuthenticationFailure)]
    [InlineData(ErrorCategory.UpstreamOutage)]
    public void Describe_WithValidCategory_ReturnsNonEmptyDescription(ErrorCategory category)
    {
        var description = _classifier.Describe(category);

        description.Should().NotBeNullOrEmpty();
        description.Length.Should().BeGreaterThan(10);
    }

    #endregion

    #region Remediation Tests

    [Theory]
    [InlineData(ErrorCategory.MissingAcknowledgement)]
    [InlineData(ErrorCategory.ConnectorTimeout)]
    [InlineData(ErrorCategory.AuthenticationFailure)]
    [InlineData(ErrorCategory.UpstreamOutage)]
    public void GetRemediation_WithValidCategory_ReturnsActionableRemedy(ErrorCategory category)
    {
        var remediation = _classifier.GetRemediation(category);

        remediation.Should().NotBeNullOrEmpty();
        remediation.Length.Should().BeGreaterThan(20);
        remediation.Should().ContainAny("Check", "Retry", "Verify", "Review", "Rotate", "Validate", "Repair", "Back");
    }

    #endregion

    #region Fallback Reason Tests

    [Fact]
    public void GetFallbackReason_WithUnknown_ReturnsNoRuleMatched()
    {
        var reason = _classifier.GetFallbackReason(ErrorCategory.Unknown);

        reason.Should().Contain("No deterministic rule matched");
    }

    [Fact]
    public void GetFallbackReason_WithKnownCategory_ReturnsDeterministicSelected()
    {
        var reason = _classifier.GetFallbackReason(ErrorCategory.MissingAcknowledgement);

        reason.Should().Contain("Deterministic classifier selected");
    }

    #endregion
}
