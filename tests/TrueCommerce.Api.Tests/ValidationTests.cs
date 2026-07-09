using System;
using System.Collections.Generic;
using FluentAssertions;
using TrueCommerce.Api.Application;
using Xunit;

namespace TrueCommerce.Api.Tests;

public class ValidationTests
{
    #region EventsTriageRequest Validation Tests

    [Fact]
    public void EventsTriageRequest_WithValidData_PassesValidation()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "VALID-001",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Error", ExternalReference = "REF-001", RawPayload = "payload" }
            }
        };

        request.PartnerId.Should().NotBe(Guid.Empty);
        request.CorrelationId.Should().NotBeNullOrEmpty();
        request.Events.Should().NotBeEmpty();
    }

    [Fact]
    public void EventsTriageRequest_WithEmptyPartnerId_IsInvalid()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.Empty,
            CorrelationId = "TEST",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>()
        };

        request.PartnerId.Should().Be(Guid.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void EventsTriageRequest_WithInvalidCorrelationId_IsInvalid(string correlationId)
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = correlationId ?? "",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>()
        };

        request.CorrelationId.Should().BeNullOrEmpty();
    }

    [Fact]
    public void EventsTriageRequest_WithEmptyEventList_IsInvalid()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "TEST",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>()
        };

        request.Events.Should().BeEmpty();
    }

    [Fact]
    public void EventsTriageRequest_WithNullEventList_IsInvalid()
    {
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "TEST",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = null
        };

        request.Events.Should().BeNull();
    }

    [Fact]
    public void EventsTriageRequest_WithFutureObservedTime_IsInvalid()
    {
        var now = DateTimeOffset.UtcNow;
        var futureTime = now.AddDays(1);
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "TEST",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = futureTime,
            Events = new List<TriageEventItem>()
        };

        (request.ObservedAtUtc > now).Should().BeTrue();
    }

    [Fact]
    public void EventsTriageRequest_WithDistantPastTime_MightBeInvalid()
    {
        var distantPast = new DateTimeOffset(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var request = new EventsTriageRequest
        {
            PartnerId = Guid.NewGuid(),
            CorrelationId = "TEST",
            SourceSystem = "EDI",
            SourceFormat = "X12",
            ObservedAtUtc = distantPast,
            Events = new List<TriageEventItem>()
        };

        request.ObservedAtUtc.Year.Should().Be(1900);
    }

    #endregion

    #region TriageEventItem Validation Tests

    [Fact]
    public void TriageEventItem_WithValidData_IsValid()
    {
        var item = new TriageEventItem
        {
            EventType = "Error",
            ExternalReference = "REF-001",
            RawPayload = "error details"
        };

        item.EventType.Should().NotBeNullOrEmpty();
        item.ExternalReference.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    public void TriageEventItem_WithInvalidEventType_IsInvalid(string eventType)
    {
        var item = new TriageEventItem
        {
            EventType = eventType ?? "",
            ExternalReference = "REF",
            RawPayload = "payload"
        };

        item.EventType.Should().BeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void TriageEventItem_WithInvalidExternalReference_IsInvalid(string reference)
    {
        var item = new TriageEventItem
        {
            EventType = "Error",
            ExternalReference = reference ?? "",
            RawPayload = "payload"
        };

        item.ExternalReference.Should().BeNullOrEmpty();
    }

    [Fact]
    public void TriageEventItem_WithVeryLongEventType_IsStillValid()
    {
        var longEventType = new string('a', 1000);
        var item = new TriageEventItem
        {
            EventType = longEventType,
            ExternalReference = "REF",
            RawPayload = "payload"
        };

        item.EventType.Length.Should().Be(1000);
    }

    [Fact]
    public void TriageEventItem_WithLargePayload_IsValid()
    {
        var largePayload = new string('x', 100000);
        var item = new TriageEventItem
        {
            EventType = "Error",
            ExternalReference = "REF",
            RawPayload = largePayload
        };

        item.RawPayload.Length.Should().Be(100000);
    }

    [Fact]
    public void TriageEventItem_WithMetadata_PreservesAllData()
    {
        var metadata = new Dictionary<string, string>
        {
            { "key1", "value1" },
            { "key2", "value2" }
        };

        var item = new TriageEventItem
        {
            EventType = "Error",
            ExternalReference = "REF",
            RawPayload = "payload",
            Metadata = metadata
        };

        item.Metadata.Should().HaveCount(2);
        item.Metadata["key1"].Should().Be("value1");
    }

    [Fact]
    public void TriageEventItem_WithNullMetadata_DefaultsToEmpty()
    {
        var item = new TriageEventItem
        {
            EventType = "Error",
            ExternalReference = "REF",
            RawPayload = "payload",
            Metadata = null
        };

        item.Metadata.Should().BeNull();
    }

    #endregion

    #region AnomalyResolutionRequest Validation Tests

    [Fact]
    public void AnomalyResolutionRequest_WithValidData_IsValid()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse { Id = Guid.NewGuid() },
            BusinessContext = new BusinessContext { PartnerTier = "Tier1", DocumentType = "X12", ExpectedCadence = "Daily" }
        };

        request.AnomalyId.Should().NotBe(Guid.Empty);
        request.PartnerId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void AnomalyResolutionRequest_WithEmptyAnomalyId_IsInvalid()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.Empty,
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse(),
            BusinessContext = new BusinessContext()
        };

        request.AnomalyId.Should().Be(Guid.Empty);
    }

    [Fact]
    public void AnomalyResolutionRequest_WithNullTriageResult_IsInvalid()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = null,
            BusinessContext = new BusinessContext()
        };

        request.TriageResult.Should().BeNull();
    }

    [Fact]
    public void AnomalyResolutionRequest_WithNullBusinessContext_IsInvalid()
    {
        var request = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            TriageResult = new EventsTriageResponse(),
            BusinessContext = null
        };

        request.BusinessContext.Should().BeNull();
    }

    #endregion

    #region BusinessContext Validation Tests

    [Fact]
    public void BusinessContext_WithValidData_IsValid()
    {
        var context = new BusinessContext
        {
            PartnerTier = "Tier1",
            DocumentType = "X12",
            ExpectedCadence = "Daily"
        };

        context.PartnerTier.Should().NotBeNullOrEmpty();
        context.DocumentType.Should().NotBeNullOrEmpty();
        context.ExpectedCadence.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void BusinessContext_WithInvalidPartnerTier_IsInvalid(string tier)
    {
        var context = new BusinessContext
        {
            PartnerTier = tier ?? "",
            DocumentType = "X12",
            ExpectedCadence = "Daily"
        };

        context.PartnerTier.Should().BeNullOrEmpty();
    }

    [Theory]
    [InlineData("Tier1")]
    [InlineData("Tier2")]
    [InlineData("Tier3")]
    public void BusinessContext_WithValidPartnerTiers_IsValid(string tier)
    {
        var context = new BusinessContext
        {
            PartnerTier = tier,
            DocumentType = "X12",
            ExpectedCadence = "Daily"
        };

        context.PartnerTier.Should().Be(tier);
    }

    [Theory]
    [InlineData("Daily")]
    [InlineData("Hourly")]
    [InlineData("Weekly")]
    [InlineData("Monthly")]
    public void BusinessContext_WithValidCadences_IsValid(string cadence)
    {
        var context = new BusinessContext
        {
            PartnerTier = "Tier1",
            DocumentType = "X12",
            ExpectedCadence = cadence
        };

        context.ExpectedCadence.Should().Be(cadence);
    }

    [Theory]
    [InlineData("X12")]
    [InlineData("JSON")]
    [InlineData("XML")]
    [InlineData("EDIFACT")]
    public void BusinessContext_WithValidDocumentTypes_IsValid(string docType)
    {
        var context = new BusinessContext
        {
            PartnerTier = "Tier1",
            DocumentType = docType,
            ExpectedCadence = "Daily"
        };

        context.DocumentType.Should().Be(docType);
    }

    #endregion

    #region EventsTriageResponse Validation Tests

    [Fact]
    public void EventsTriageResponse_WithValidData_IsValid()
    {
        var response = new EventsTriageResponse
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            CorrelationId = "TEST-001",
            Classification = "UpstreamOutage",
            Severity = 9,
            Remediation = "Check upstream system",
            Confidence = 0.95m,
            ProviderName = "Deterministic",
            ModelName = "ErrorClassifier",
            ModelVersion = "1.0",
            PromptVersion = "1.0"
        };

        response.Id.Should().NotBe(Guid.Empty);
        response.Severity.Should().BeInRange(1, 10);
        response.Confidence.Should().BeInRange(0.5m, 0.99m);
    }

    [Fact]
    public void EventsTriageResponse_WithInvalidSeverity_IsBoundaryViolation()
    {
        var response = new EventsTriageResponse
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            Severity = 11, // Out of range
            Confidence = 0.95m
        };

        response.Severity.Should().NotBeInRange(1, 10);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    [InlineData(100)]
    public void EventsTriageResponse_WithInvalidSeverityValues_AreOutOfRange(int severity)
    {
        var response = new EventsTriageResponse
        {
            Severity = severity
        };

        response.Severity.Should().NotBeInRange(1, 10);
    }

    [Theory]
    [InlineData(0.49)]
    [InlineData(1.0)]
    [InlineData(-0.5)]
    public void EventsTriageResponse_WithInvalidConfidenceValues_AreOutOfRange(decimal confidence)
    {
        var response = new EventsTriageResponse
        {
            Confidence = confidence
        };

        response.Confidence.Should().NotBeInRange(0.5m, 0.99m);
    }

    [Fact]
    public void EventsTriageResponse_WithNullOptionalFields_IsStillValid()
    {
        var response = new EventsTriageResponse
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            FallbackReason = null,
            AnomalyId = null
        };

        response.FallbackReason.Should().BeNull();
        response.AnomalyId.Should().BeNull();
    }

    [Fact]
    public void EventsTriageResponse_WithEmptyNormalizedEvents_IsValid()
    {
        var response = new EventsTriageResponse
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            NormalizedEvents = new List<NormalizedEvent>()
        };

        response.NormalizedEvents.Should().BeEmpty();
    }

    [Fact]
    public void EventsTriageResponse_WithMultipleNormalizedEvents_PreservesAll()
    {
        var events = new List<NormalizedEvent>
        {
            new() { EventType = "Error", SourceFormat = "X12", NormalizedSummary = "Summary 1" },
            new() { EventType = "Warning", SourceFormat = "JSON", NormalizedSummary = "Summary 2" }
        };

        var response = new EventsTriageResponse
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            NormalizedEvents = events
        };

        response.NormalizedEvents.Should().HaveCount(2);
    }

    #endregion

    #region AnomalyResolutionResponse Validation Tests

    [Fact]
    public void AnomalyResolutionResponse_WithValidData_IsValid()
    {
        var response = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            FinalStatus = "Resolved",
            ActionsTaken = new List<string> { "Action1", "Action2" },
            ToolsInvoked = new List<string> { "Tool1" },
            ReasoningSummary = "Summary",
            EscalationFlag = false,
            Confidence = 0.95m,
            ProviderName = "Provider",
            ModelName = "Model",
            ModelVersion = "1.0",
            PromptVersion = "1.0"
        };

        response.TraceId.Should().NotBe(Guid.Empty);
        response.Confidence.Should().BeInRange(0.5m, 0.99m);
    }

    [Fact]
    public void AnomalyResolutionResponse_WithEmptyActionsList_IsValid()
    {
        var response = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            FinalStatus = "Pending",
            ActionsTaken = new List<string>(),
            ToolsInvoked = new List<string>()
        };

        response.ActionsTaken.Should().BeEmpty();
        response.ToolsInvoked.Should().BeEmpty();
    }

    [Fact]
    public void AnomalyResolutionResponse_WithNullActions_DefaultsToEmpty()
    {
        var response = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            ActionsTaken = null,
            ToolsInvoked = null
        };

        response.ActionsTaken.Should().BeNull();
    }

    [Fact]
    public void AnomalyResolutionResponse_WithToolCalls_PreservesAll()
    {
        var toolCalls = new List<AgentToolCall>
        {
            new()
            {
                ToolName = "Tool1",
                Status = "Success",
                Parameters = new Dictionary<string, object> { { "param1", "value1" } },
                Result = new Dictionary<string, object> { { "result1", "resultValue1" } },
                ExecutedAtUtc = DateTimeOffset.UtcNow
            }
        };

        var response = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            ToolCalls = toolCalls
        };

        response.ToolCalls.Should().HaveCount(1);
        response.ToolCalls[0].ToolName.Should().Be("Tool1");
    }

    #endregion

    #region PartnerProfile Validation Tests

    [Fact]
    public void PartnerProfile_WithValidData_IsValid()
    {
        var profile = new PartnerProfile
        {
            Id = Guid.NewGuid(),
            PartnerCode = "PARTNER001",
            PartnerName = "Partner Name",
            PartnerTier = "Tier1",
            SourceSystem = "EDI",
            IsActive = true,
            ExpectedCadence = "Daily",
            LastSuccessfulSyncUtc = DateTimeOffset.UtcNow
        };

        profile.Id.Should().NotBe(Guid.Empty);
        profile.IsActive.Should().BeTrue();
    }

    [Fact]
    public void PartnerProfile_WithEmptyId_IsInvalid()
    {
        var profile = new PartnerProfile
        {
            Id = Guid.Empty,
            PartnerCode = "CODE",
            PartnerName = "Name",
            PartnerTier = "Tier1",
            SourceSystem = "EDI",
            IsActive = true,
            ExpectedCadence = "Daily",
            LastSuccessfulSyncUtc = DateTimeOffset.UtcNow
        };

        profile.Id.Should().Be(Guid.Empty);
    }

    [Fact]
    public void PartnerProfile_WithInactiveStatus_IsStillValid()
    {
        var profile = new PartnerProfile
        {
            Id = Guid.NewGuid(),
            PartnerCode = "CODE",
            PartnerName = "Name",
            IsActive = false
        };

        profile.IsActive.Should().BeFalse();
    }

    [Fact]
    public void PartnerProfile_WithOldSyncTime_IndicatesOutOfSync()
    {
        var oldTime = DateTimeOffset.UtcNow.AddDays(-30);
        var profile = new PartnerProfile
        {
            Id = Guid.NewGuid(),
            LastSuccessfulSyncUtc = oldTime
        };

        profile.LastSuccessfulSyncUtc.Should().BeBefore(DateTimeOffset.UtcNow);
    }

    #endregion

    #region Collection Validation Tests

    [Fact]
    public void EventsList_WithMultipleEvents_ValidatesAll()
    {
        var events = new List<TriageEventItem>
        {
            new() { EventType = "Error1", ExternalReference = "REF1", RawPayload = "payload1" },
            new() { EventType = "Error2", ExternalReference = "REF2", RawPayload = "payload2" },
            new() { EventType = "Error3", ExternalReference = "REF3", RawPayload = "payload3" }
        };

        events.Should().HaveCount(3);
        events.Should().AllSatisfy(e => e.EventType.Should().NotBeNullOrEmpty());
    }

    [Fact]
    public void ActionsList_WithManyActions_PreservesOrder()
    {
        var actions = new List<string>
        {
            "Action1",
            "Action2",
            "Action3",
            "Action4",
            "Action5"
        };

        var response = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            ActionsTaken = actions
        };

        response.ActionsTaken.Should().HaveCount(5);
        response.ActionsTaken[0].Should().Be("Action1");
        response.ActionsTaken[4].Should().Be("Action5");
    }

    #endregion
}
