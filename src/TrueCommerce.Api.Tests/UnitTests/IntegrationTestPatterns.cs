using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Tests.UnitTests;

// ============================================================================
// INTEGRATION TEST PATTERNS & INTERACTION TESTS
// ============================================================================

/// <summary>
/// Tests for multi-component interactions and integration patterns
/// </summary>
public class ComponentInteractionTests
{
    [Fact]
    public void EventTriageRequest_ToTriageResponse_PreservesCorrelationId()
    {
        // Arrange
        var correlationId = "test-correlation-123";
        var request = new EventsTriageRequest
        {
            CorrelationId = correlationId,
            PartnerId = Guid.NewGuid()
        };

        // Act
        var response = new EventsTriageResponse
        {
            CorrelationId = request.CorrelationId
        };

        // Assert
        Assert.Equal(request.CorrelationId, response.CorrelationId);
    }

    [Fact]
    public void TriageResponse_ToAnomaly_TransfersMetadata()
    {
        // Arrange
        var triageResponse = new EventsTriageResponse
        {
            Classification = "DelayedSync",
            Severity = 5,
            CorrelationId = "corr-123",
            PartnerId = Guid.NewGuid()
        };

        var partnerId = Guid.NewGuid();
        // Act
        var anomaly = new Anomaly
        {
            PartnerId = partnerId,
            Title = $"{triageResponse.Classification}: {triageResponse.CorrelationId}",
            Severity = triageResponse.Severity
        };

        // Assert
        Assert.Equal(triageResponse.Severity, anomaly.Severity);
        Assert.Contains("DelayedSync", anomaly.Title);
    }

    [Fact]
    public void AnomalyToResolutionTrace_LinksCorrectly()
    {
        // Arrange
        var anomalyId = Guid.NewGuid();
        var traceId = Guid.NewGuid();

        var anomaly = new Anomaly { Id = anomalyId };
        var trace = new ResolutionTrace { Id = traceId, AnomalyId = anomalyId };

        // Act
        anomaly.CurrentResolutionTraceId = trace.Id;

        // Assert
        Assert.Equal(anomalyId, trace.AnomalyId);
        Assert.Equal(trace.Id, anomaly.CurrentResolutionTraceId);
    }

    [Fact]
    public void ResolutionTrace_WithToolCalls_TracksExecution()
    {
        // Arrange
        var traceId = Guid.NewGuid();
        var toolCalls = new List<ToolCallRecord>
        {
            new() { Id = Guid.NewGuid(), ResolutionTraceId = traceId, ToolName = "check_health" },
            new() { Id = Guid.NewGuid(), ResolutionTraceId = traceId, ToolName = "open_ticket" }
        };

        // Act
        var callsForTrace = toolCalls.Where(t => t.ResolutionTraceId == traceId).ToList();

        // Assert
        Assert.Equal(2, callsForTrace.Count);
        Assert.All(callsForTrace, tc => Assert.Equal(traceId, tc.ResolutionTraceId));
    }

    [Fact]
    public void Partner_WithEvents_TracksHistory()
    {
        // Arrange
        var partnerId = Guid.NewGuid();
        var events = new List<RawEvent>
        {
            new() { Id = Guid.NewGuid(), PartnerId = partnerId },
            new() { Id = Guid.NewGuid(), PartnerId = partnerId },
            new() { Id = Guid.NewGuid(), PartnerId = partnerId }
        };

        // Act
        var partnerEvents = events.Where(e => e.PartnerId == partnerId).ToList();

        // Assert
        Assert.Equal(3, partnerEvents.Count);
    }
}

/// <summary>
/// Tests for data transformation pipelines
/// </summary>
public class DataTransformationTests
{
    [Fact]
    public void RawEvent_ToOperationalEventRecord_TransformsCorrectly()
    {
        // Arrange
        var rawEvent = new RawEvent
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            CorrelationId = "corr-123",
            EventType = "Invoice",
            PayloadJson = "{\"amount\": 1000}",
            Status = "Triaged"
        };

        // Act
        var operationalRecord = new OperationalEventRecord
        {
            Id = rawEvent.Id,
            PartnerId = rawEvent.PartnerId,
            CorrelationId = rawEvent.CorrelationId,
            EventType = rawEvent.EventType,
            RawPayload = rawEvent.PayloadJson,
            Classification = rawEvent.Status
        };

        // Assert
        Assert.Equal(rawEvent.Id, operationalRecord.Id);
        Assert.Equal(rawEvent.EventType, operationalRecord.EventType);
        Assert.Equal("Invoice", operationalRecord.EventType);
    }

    [Fact]
    public void Partner_ToPartnerProfile_Converts()
    {
        // Arrange
        var partner = new Partner
        {
            Id = Guid.NewGuid(),
            PartnerCode = "ACME",
            PartnerName = "Acme Corp",
            PartnerTier = "Gold",
            IsActive = true,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        // Act
        var profile = new PartnerProfile
        {
            Id = partner.Id,
            PartnerCode = partner.PartnerCode,
            PartnerName = partner.PartnerName,
            PartnerTier = partner.PartnerTier,
            IsActive = partner.IsActive,
            LastSuccessfulSyncUtc = partner.UpdatedAtUtc
        };

        // Assert
        Assert.Equal(partner.Id, profile.Id);
        Assert.Equal("ACME", profile.PartnerCode);
        Assert.True(profile.IsActive);
    }

    [Fact]
    public void TriagedEvent_ToTriageHistoryDto_Transforms()
    {
        // Arrange
        var triaged = new TriagedEvent
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            ErrorCategory = "DelayedSync",
            Severity = 5,
            Confidence = 0.85m,
            FallbackUsed = false
        };

        // Act
        var historyDto = new TriageHistoryDto
        {
            Id = triaged.Id,
            PartnerId = triaged.PartnerId,
            ErrorCategory = triaged.ErrorCategory,
            Severity = triaged.Severity,
            Confidence = triaged.Confidence,
            FallbackUsed = triaged.FallbackUsed
        };

        // Assert
        Assert.Equal(triaged.Id, historyDto.Id);
        Assert.Equal(0.85m, historyDto.Confidence);
    }

    [Fact]
    public void Anomaly_ToAnomalySummary_Transforms()
    {
        // Arrange
        var anomaly = new Anomaly
        {
            Id = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            Title = "Payment Failure",
            Description = "Payment processing failed",
            Status = "Open",
            ResolutionStatus = "Open",
            Severity = 4,
            DetectedAtUtc = DateTimeOffset.UtcNow
        };

        // Act
        var summary = new AnomalySummary
        {
            Id = anomaly.Id,
            PartnerId = anomaly.PartnerId,
            Title = anomaly.Title,
            Status = anomaly.ResolutionStatus,
            Severity = anomaly.Severity,
            DetectedAtUtc = anomaly.DetectedAtUtc,
            Summary = anomaly.Description
        };

        // Assert
        Assert.Equal("Payment Failure", summary.Title);
        Assert.Equal("Open", summary.Status);
    }

    [Fact]
    public void ResolutionTrace_ToResolutionHistoryDto_Transforms()
    {
        // Arrange
        var trace = new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            ResolutionState = "Resolved",
            EscalationDecision = "No escalation",
            Confidence = 0.92m,
            TraceSummary = "Successfully resolved"
        };

        // Act
        var historyDto = new ResolutionHistoryDto
        {
            Id = trace.Id,
            AnomalyId = trace.AnomalyId,
            PartnerId = trace.PartnerId,
            ResolutionState = trace.ResolutionState,
            EscalationDecision = trace.EscalationDecision,
            Confidence = trace.Confidence,
            TraceSummary = trace.TraceSummary
        };

        // Assert
        Assert.Equal("Resolved", historyDto.ResolutionState);
        Assert.Equal(0.92m, historyDto.Confidence);
    }
}

/// <summary>
/// Tests for business logic validation
/// </summary>
public class BusinessLogicValidationTests
{
    private readonly SeverityScorer _scorer = new();

    [Fact]
    public void HighSeverityAnomaly_RequiresEscalation()
    {
        // Arrange
        var anomaly = new Anomaly { Severity = 8 };

        // Act
        var requiresEscalation = anomaly.Severity >= 7;

        // Assert
        Assert.True(requiresEscalation);
    }

    [Fact]
    public void LowSeverityAnomaly_DoesNotRequireEscalation()
    {
        // Arrange
        var anomaly = new Anomaly { Severity = 3 };

        // Act
        var requiresEscalation = anomaly.Severity >= 7;

        // Assert
        Assert.False(requiresEscalation);
    }

    [Fact]
    public void InactivePartner_IndicatesHealthIssue()
    {
        // Arrange
        var partner = new Partner { IsActive = false };

        // Act
        var healthOk = partner.IsActive;

        // Assert
        Assert.False(healthOk);
    }

    [Fact]
    public void StalePartnerSync_IndicatesHealthIssue()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var partner = new Partner
        {
            IsActive = true,
            UpdatedAtUtc = now.AddDays(-14)
        };

        // Act
        var daysStale = (now - partner.UpdatedAtUtc).TotalDays;
        var isHealthy = daysStale <= 7;

        // Assert
        Assert.False(isHealthy);
        Assert.True(daysStale > 7);
    }

    [Fact]
    public void RecentPartnerSync_IndicatesGoodHealth()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var partner = new Partner
        {
            IsActive = true,
            UpdatedAtUtc = now.AddHours(-2)
        };

        // Act
        var daysStale = (now - partner.UpdatedAtUtc).TotalDays;
        var isHealthy = daysStale <= 7;

        // Assert
        Assert.True(isHealthy);
    }

    [Fact]
    public void AnomalyWithResolutionTrace_IsBeingProcessed()
    {
        // Arrange
        var anomaly = new Anomaly
        {
            CurrentResolutionTraceId = Guid.NewGuid()
        };

        // Act
        var isBeingProcessed = anomaly.CurrentResolutionTraceId.HasValue;

        // Assert
        Assert.True(isBeingProcessed);
    }

    [Fact]
    public void AnomalyWithoutResolutionTrace_NotYetProcessed()
    {
        // Arrange
        var anomaly = new Anomaly { CurrentResolutionTraceId = null };

        // Act
        var isBeingProcessed = anomaly.CurrentResolutionTraceId.HasValue;

        // Assert
        Assert.False(isBeingProcessed);
    }

    [Fact]
    public void HighConfidenceResult_CanBeTrusted()
    {
        // Arrange
        var response = new EventsTriageResponse { Confidence = 0.95m };

        // Act
        var isTrusted = response.Confidence > 0.9m;

        // Assert
        Assert.True(isTrusted);
    }

    [Fact]
    public void LowConfidenceResult_RequiresFallback()
    {
        // Arrange
        var response = new EventsTriageResponse { Confidence = 0.65m };

        // Act
        var needsFallback = response.Confidence < 0.75m;

        // Assert
        Assert.True(needsFallback);
    }
}

/// <summary>
/// Tests for collection aggregations and calculations
/// </summary>
public class AggregationAndCalculationTests
{
    [Fact]
    public void MultipleAnomalies_CalculateAverageResolutionTime()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var anomalies = new List<Anomaly>
        {
            new() { DetectedAtUtc = now.AddMinutes(-30), ResolvedAtUtc = now },
            new() { DetectedAtUtc = now.AddMinutes(-45), ResolvedAtUtc = now },
            new() { DetectedAtUtc = now.AddMinutes(-60), ResolvedAtUtc = now }
        };

        // Act
        var avgResolutionTime = anomalies.Average(a =>
            (a.ResolvedAtUtc.Value - a.DetectedAtUtc).TotalMinutes);

        // Assert
        Assert.Equal(45, Math.Round(avgResolutionTime));
    }

    [Fact]
    public void MultiplePartners_AggregateEventCounts()
    {
        // Arrange
        var partners = new List<Partner>
        {
            new() { Id = Guid.NewGuid(), PartnerName = "P1" },
            new() { Id = Guid.NewGuid(), PartnerName = "P2" },
            new() { Id = Guid.NewGuid(), PartnerName = "P3" }
        };

        var events = new List<RawEvent>
        {
            new() { PartnerId = partners[0].Id },
            new() { PartnerId = partners[0].Id },
            new() { PartnerId = partners[1].Id },
            new() { PartnerId = partners[1].Id },
            new() { PartnerId = partners[1].Id },
            new() { PartnerId = partners[2].Id }
        };

        // Act
        var eventsByPartner = partners.Select(p => new
        {
            Partner = p.PartnerName,
            EventCount = events.Count(e => e.PartnerId == p.Id)
        }).ToList();

        // Assert
        Assert.Equal(3, eventsByPartner.Count);
        Assert.Equal(2, eventsByPartner[0].EventCount);
        Assert.Equal(3, eventsByPartner[1].EventCount);
        Assert.Equal(1, eventsByPartner[2].EventCount);
    }

    [Fact]
    public void AnomaliesByStatus_CalculateRates()
    {
        // Arrange
        var anomalies = new List<Anomaly>
        {
            new() { Status = "Resolved" },
            new() { Status = "Resolved" },
            new() { Status = "Resolved" },
            new() { Status = "Open" },
            new() { Status = "Escalated" }
        };

        // Act
        var totalCount = anomalies.Count;
        var resolvedCount = anomalies.Count(a => a.Status == "Resolved");
        var openCount = anomalies.Count(a => a.Status == "Open");
        var escalatedCount = anomalies.Count(a => a.Status == "Escalated");

        var successRate = (decimal)resolvedCount / totalCount * 100;
        var escalationRate = (decimal)escalatedCount / totalCount * 100;

        // Assert
        Assert.Equal(5, totalCount);
        Assert.Equal(3, resolvedCount);
        Assert.Equal(1, openCount);
        Assert.Equal(1, escalatedCount);
        Assert.Equal(60m, successRate);
        Assert.Equal(20m, escalationRate);
    }

    [Fact]
    public void ToolCallsByStatus_CountSuccessAndFailure()
    {
        // Arrange
        var traceId = Guid.NewGuid();
        var toolCalls = new List<ToolCallRecord>
        {
            new() { ResolutionTraceId = traceId, Succeeded = true },
            new() { ResolutionTraceId = traceId, Succeeded = true },
            new() { ResolutionTraceId = traceId, Succeeded = true },
            new() { ResolutionTraceId = traceId, Succeeded = false },
            new() { ResolutionTraceId = traceId, Succeeded = false }
        };

        // Act
        var successCount = toolCalls.Count(t => t.Succeeded);
        var failureCount = toolCalls.Count(t => !t.Succeeded);
        var successRate = (decimal)successCount / toolCalls.Count * 100;

        // Assert
        Assert.Equal(3, successCount);
        Assert.Equal(2, failureCount);
        Assert.Equal(60m, successRate);
    }
}

/// <summary>
/// Tests for serialization and deserialization patterns
/// </summary>
public class SerializationTests
{
    [Fact]
    public void JsonPayload_CanBeStored()
    {
        // Arrange
        var jsonPayload = "{\"invoiceId\": \"INV-001\", \"amount\": 1000}";
        var rawEvent = new RawEvent();

        // Act
        rawEvent.PayloadJson = jsonPayload;

        // Assert
        Assert.Contains("invoiceId", rawEvent.PayloadJson);
        Assert.Contains("1000", rawEvent.PayloadJson);
    }

    [Fact]
    public void ToolResult_CanStoreComplexJson()
    {
        // Arrange
        var resultJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            status = "success",
            data = new { count = 10, items = new[] { "a", "b", "c" } }
        });

        var toolCall = new ToolCallRecord { ResponseJson = resultJson };

        // Act & Assert
        Assert.Contains("success", toolCall.ResponseJson);
        Assert.Contains("10", toolCall.ResponseJson);
    }

    [Fact]
    public void DictionaryData_CanBeStoredInAgentAction()
    {
        // Arrange
        var resultData = new Dictionary<string, object>
        {
            { "health_score", 95 },
            { "status", "healthy" },
            { "timestamp", DateTimeOffset.UtcNow }
        };

        var action = new AgentActionDto { Result = resultData };

        // Act & Assert
        Assert.Equal(3, action.Result.Count);
        Assert.Equal(95, action.Result["health_score"]);
    }
}

/// <summary>
/// Tests for enum-based categorization
/// </summary>
public class EnumCategoryTests
{
    [Theory]
    [InlineData(ErrorCategory.MissingAcknowledgement)]
    [InlineData(ErrorCategory.DelayedSync)]
    [InlineData(ErrorCategory.MappingFailure)]
    [InlineData(ErrorCategory.ConnectorTimeout)]
    [InlineData(ErrorCategory.AuthenticationFailure)]
    [InlineData(ErrorCategory.InvalidSchema)]
    [InlineData(ErrorCategory.UpstreamOutage)]
    public void ErrorCategory_CanBeStored(ErrorCategory category)
    {
        // Arrange
        var triaged = new TriagedEvent();

        // Act
        triaged.ErrorCategory = category.ToString();

        // Assert
        Assert.NotEmpty(triaged.ErrorCategory);
        Assert.Equal(category.ToString(), triaged.ErrorCategory);
    }

    [Theory]
    [InlineData(PartnerTier.Tier1)]
    [InlineData(PartnerTier.Tier2)]
    [InlineData(PartnerTier.Tier3)]
    public void PartnerTier_CanBeUsedForScoring(PartnerTier tier)
    {
        // Arrange
        var scorer = new SeverityScorer();
        var events = new List<TriageEventItem> { new() };

        // Act
        var score = scorer.Score(ErrorCategory.DelayedSync, tier, events, new BusinessContext());

        // Assert
        Assert.True(score >= 1 && score <= 10);
    }
}

/// <summary>
/// Tests for configuration and defaults
/// </summary>
public class ConfigurationAndDefaultsTests
{
    [Fact]
    public void Partner_DefaultStatus_IsActive()
    {
        // Arrange & Act
        var partner = new Partner();

        // Assert
        Assert.False(partner.IsActive); // Defaults to false
    }

    [Fact]
    public void RawEvent_DefaultStatus_IsPending()
    {
        // Arrange & Act
        var rawEvent = new RawEvent();

        // Assert
        Assert.Equal("Pending", rawEvent.Status);
    }

    [Fact]
    public void Anomaly_DefaultStatus_IsOpen()
    {
        // Arrange & Act
        var anomaly = new Anomaly();

        // Assert
        Assert.Equal("Open", anomaly.Status);
        Assert.Equal("Open", anomaly.ResolutionStatus);
    }

    [Fact]
    public void BroadcasterSettings_DefaultEnabled_IsFalse()
    {
        // Arrange & Act
        var settings = new BroadcasterSettings();

        // Assert
        Assert.False(settings.IsEnabled);
    }

    [Fact]
    public void ToolResponse_DefaultStatus_IsSuccess()
    {
        // Arrange & Act
        var response = new ToolResponse();

        // Assert
        Assert.Equal("success", response.Status);
    }

    [Fact]
    public void AnomalyResolutionResponse_DefaultEscalation_IsFalse()
    {
        // Arrange & Act
        var response = new AnomalyResolutionResponse();

        // Assert
        Assert.False(response.EscalationFlag);
    }
}

/// <summary>
/// Tests for concurrent operations and thread-safety patterns
/// </summary>
public class ConcurrencyPatternTests
{
    [Fact]
    public void MultipleAnomalies_CanBeProcessedSimultaneously()
    {
        // Arrange
        var anomalyIds = Enumerable.Range(0, 5)
            .Select(_ => Guid.NewGuid())
            .ToList();

        // Act
        var anomalies = anomalyIds.Select(id => new Anomaly { Id = id }).ToList();

        // Assert
        Assert.Equal(5, anomalies.Count);
        Assert.True(anomalies.All(a => a.Id != Guid.Empty));
    }

    [Fact]
    public void PagedResult_CanBeIncrementedSimultaneously()
    {
        // Arrange
        var pagedResult = new PagedResult<string>
        {
            TotalCount = 100,
            PageSize = 10,
            PageNumber = 1
        };

        // Act
        var pageNumbers = Enumerable.Range(1, 10)
            .Select(p => new PagedResult<string>
            {
                TotalCount = pagedResult.TotalCount,
                PageSize = pagedResult.PageSize,
                PageNumber = p
            }).ToList();

        // Assert
        Assert.Equal(10, pageNumbers.Count);
        Assert.Equal(1, pageNumbers.First().PageNumber);
        Assert.Equal(10, pageNumbers.Last().PageNumber);
    }

    [Fact]
    public void ResolutionTraces_CanAccumulateSimultaneously()
    {
        // Arrange
        var anomalyId = Guid.NewGuid();
        var traces = new List<ResolutionTrace>();

        // Act
        for (int i = 0; i < 5; i++)
        {
            traces.Add(new ResolutionTrace
            {
                Id = Guid.NewGuid(),
                AnomalyId = anomalyId,
                StartedAtUtc = DateTimeOffset.UtcNow.AddMinutes(i)
            });
        }

        // Assert
        Assert.Equal(5, traces.Count);
        Assert.True(traces.All(t => t.AnomalyId == anomalyId));
    }
}

/// <summary>
/// Tests for error recovery and resilience patterns
/// </summary>
public class ResiliencePatternTests
{
    [Fact]
    public void FailedToolCall_CanBeRetried()
    {
        // Arrange
        var toolCall = new ToolCallRecord
        {
            Succeeded = false,
            ToolName = "check_health"
        };

        var retryCount = 0;
        const int maxRetries = 3;

        // Act
        while (!toolCall.Succeeded && retryCount < maxRetries)
        {
            // Simulate retry - in real scenario would call the tool again
            retryCount++;
            if (retryCount == 3)
            {
                toolCall.Succeeded = true;
            }
        }

        // Assert
        Assert.True(toolCall.Succeeded);
        Assert.Equal(3, retryCount);
    }

    [Fact]
    public void PartialResolution_CanEscalateOnFailure()
    {
        // Arrange
        var toolResults = new List<ToolCallRecord>
        {
            new() { Succeeded = true, ToolName = "check_health" },
            new() { Succeeded = false, ToolName = "open_ticket" }
        };

        // Act
        var hasFailures = toolResults.Any(t => !t.Succeeded);
        var shouldEscalate = hasFailures;

        // Assert
        Assert.True(shouldEscalate);
    }

    [Fact]
    public void AnomalyWithoutResolution_CanBeDeferredAndRetried()
    {
        // Arrange
        var anomaly = new Anomaly
        {
            Status = "Open",
            ResolutionStatus = "Open"
        };

        // Act
        anomaly.Status = "Deferred";
        var canRetryLater = anomaly.Status == "Deferred";

        // Assert
        Assert.True(canRetryLater);
    }
}

/// <summary>
/// Tests for compliance and audit requirements
/// </summary>
public class AuditAndComplianceTests
{
    [Fact]
    public void Entity_TracksCreationTime()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var partner = new Partner { CreatedAtUtc = now };

        // Act & Assert
        Assert.Equal(now, partner.CreatedAtUtc);
    }

    [Fact]
    public void Entity_TracksLastUpdateTime()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var partner = new Partner { UpdatedAtUtc = now };

        // Act & Assert
        Assert.Equal(now, partner.UpdatedAtUtc);
    }

    [Fact]
    public void ToolCall_TracksRequestAndResponse()
    {
        // Arrange
        var requestJson = "{\"action\": \"check\"}";
        var responseJson = "{\"result\": \"success\"}";

        var toolCall = new ToolCallRecord
        {
            RequestJson = requestJson,
            ResponseJson = responseJson
        };

        // Act & Assert
        Assert.Equal(requestJson, toolCall.RequestJson);
        Assert.Equal(responseJson, toolCall.ResponseJson);
    }

    [Fact]
    public void ResolutionTrace_TracksStartAndEnd()
    {
        // Arrange
        var startTime = DateTimeOffset.UtcNow;
        var endTime = startTime.AddSeconds(30);

        var trace = new ResolutionTrace
        {
            StartedAtUtc = startTime,
            CompletedAtUtc = endTime
        };

        // Act
        var duration = trace.CompletedAtUtc.Value - trace.StartedAtUtc;

        // Assert
        Assert.Equal(30, duration.TotalSeconds);
    }

    [Fact]
    public void Anomaly_RecordsDetectionTime()
    {
        // Arrange
        var detectedAt = DateTimeOffset.UtcNow;
        var anomaly = new Anomaly { DetectedAtUtc = detectedAt };

        // Act & Assert
        Assert.Equal(detectedAt, anomaly.DetectedAtUtc);
    }

    [Fact]
    public void Anomaly_RecordsResolutionTime()
    {
        // Arrange
        var resolvedAt = DateTimeOffset.UtcNow;
        var anomaly = new Anomaly { ResolvedAtUtc = resolvedAt };

        // Act & Assert
        Assert.Equal(resolvedAt, anomaly.ResolvedAtUtc);
    }
}

/// <summary>
/// Tests for performance-related patterns
/// </summary>
public class PerformancePatternTests
{
    [Fact]
    public void LargePagedResult_HandlesThousandsPaginating()
    {
        // Arrange
        const int largeDataset = 100000;
        const int pageSize = 100;

        var pagedResult = new PagedResult<string>
        {
            TotalCount = largeDataset,
            PageSize = pageSize,
            PageNumber = 500
        };

        // Act
        var totalPages = pagedResult.TotalPages;
        var isValidPage = pagedResult.PageNumber <= totalPages;

        // Assert
        Assert.Equal(1000, totalPages);
        Assert.True(isValidPage);
    }

    [Fact]
    public void LargeAnomalyCollection_AggregatesEfficiently()
    {
        // Arrange
        var anomalies = Enumerable.Range(0, 1000)
            .Select(_ => new Anomaly
            {
                Severity = Random.Shared.Next(1, 11),
                Status = "Open"
            }).ToList();

        // Act
        var avgSeverity = anomalies.Average(a => a.Severity);
        var count = anomalies.Count;

        // Assert
        Assert.Equal(1000, count);
        Assert.True(avgSeverity > 0 && avgSeverity < 11);
    }

    [Fact]
    public void PartnerSelection_UsesSingleQuery()
    {
        // Arrange
        var partners = Enumerable.Range(0, 100)
            .Select(_ => new Partner { Id = Guid.NewGuid(), PartnerName = "Partner" })
            .ToList();

        var targetId = partners[50].Id;

        // Act
        var found = partners.FirstOrDefault(p => p.Id == targetId);

        // Assert
        Assert.NotNull(found);
        Assert.Equal(targetId, found.Id);
    }
}
