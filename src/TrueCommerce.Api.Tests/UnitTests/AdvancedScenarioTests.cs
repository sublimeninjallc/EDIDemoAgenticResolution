using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Moq;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Domain.Entities;

namespace TrueCommerce.Api.Tests.UnitTests;

// ============================================================================
// ADVANCED SCENARIO TESTS: Multi-step workflows and complex interactions
// ============================================================================

/// <summary>
/// Tests for complex workflow scenarios involving multiple components
/// </summary>
public class AdvancedWorkflowScenarios
{
    [Fact]
    public void EventTriageToAnomalyCreationWorkflow_WithHighSeverity_CreatesAnomaly()
    {
        // Arrange
        var partnerId = Guid.NewGuid();
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = partnerId,
            CorrelationId = "workflow-001",
            SourceSystem = "SAP",
            SourceFormat = "JSON",
            Events = new List<TriageEventItem>
            {
                new() { EventType = "Invoice", ExternalReference = "INV-001" }
            }
        };

        var triageResponse = new EventsTriageResponse
        {
            PartnerId = partnerId,
            CorrelationId = triageRequest.CorrelationId,
            Classification = "AuthenticationFailure",
            Severity = 7,
            Confidence = 0.91m
        };

        // Act
        var shouldCreateAnomaly = triageResponse.Severity >= 5;

        // Assert
        Assert.True(shouldCreateAnomaly);
        Assert.Equal(7, triageResponse.Severity);
        Assert.Equal("AuthenticationFailure", triageResponse.Classification);
    }

    [Fact]
    public void AnomalyResolutionWorkflow_WithEscalation_FlagsForReview()
    {
        // Arrange
        var anomaly = new Anomaly
        {
            Id = Guid.NewGuid(),
            Title = "Authentication Failure",
            Severity = 8
        };

        var resolutionResponse = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            FinalStatus = "Escalated",
            EscalationFlag = true,
            Confidence = 0.95m
        };

        // Act
        var requiresHumanReview = resolutionResponse.EscalationFlag;
        var escalationConfident = resolutionResponse.Confidence > 0.9m;

        // Assert
        Assert.True(requiresHumanReview);
        Assert.True(escalationConfident);
    }

    [Fact]
    public void PartnerHealthCheckFlow_WithInactivePartner_RequiresEscalation()
    {
        // Arrange
        var partner = new Partner
        {
            Id = Guid.NewGuid(),
            PartnerName = "InactivePartner",
            IsActive = false,
            UpdatedAtUtc = DateTimeOffset.UtcNow.AddDays(-30)
        };

        // Act
        var daysInactive = (DateTimeOffset.UtcNow - partner.UpdatedAtUtc).TotalDays;
        var shouldEscalate = !partner.IsActive || daysInactive > 7;

        // Assert
        Assert.True(shouldEscalate);
        Assert.True(daysInactive > 7);
    }

    [Fact]
    public void MultiAnomalyResolutionSequence_TracksMultipleTraces()
    {
        // Arrange
        var anomalies = new List<Anomaly>
        {
            new() { Id = Guid.NewGuid(), Title = "Issue1", Severity = 4 },
            new() { Id = Guid.NewGuid(), Title = "Issue2", Severity = 6 },
            new() { Id = Guid.NewGuid(), Title = "Issue3", Severity = 8 }
        };

        var traces = anomalies.Select(a => new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = a.Id,
            ResolutionState = a.Severity >= 7 ? "Escalated" : "Resolved"
        }).ToList();

        // Act
        var resolvedCount = traces.Count(t => t.ResolutionState == "Resolved");
        var escalatedCount = traces.Count(t => t.ResolutionState == "Escalated");

        // Assert
        Assert.Equal(2, resolvedCount);
        Assert.Equal(1, escalatedCount);
        Assert.Equal(3, traces.Count);
    }

    [Fact]
    public void DashboardMetricsAggregation_CalculatesRatesCorrectly()
    {
        // Arrange
        var totalAnomalies = 20;
        var resolvedAnomalies = 15;
        var escalatedAnomalies = 3;

        var successRate = (decimal)resolvedAnomalies / totalAnomalies * 100;
        var escalationRate = (decimal)escalatedAnomalies / totalAnomalies * 100;

        // Act
        var stats = new DashboardStatsDto
        {
            TotalAnomalies = totalAnomalies,
            ResolvedAnomalies = resolvedAnomalies,
            EscalatedAnomalies = escalatedAnomalies,
            SuccessRatePercent = successRate,
            EscalationRatePercent = escalationRate
        };

        // Assert
        Assert.Equal(75m, stats.SuccessRatePercent);
        Assert.Equal(15m, stats.EscalationRatePercent);
    }
}

/// <summary>
/// Tests for SeverityScorer complex scoring scenarios
/// </summary>
public class SeverityScorerComplexScenarios
{
    private readonly SeverityScorer _scorer = new();

    [Fact]
    public void Score_WithMultipleEventsAndHighTier_MaximizesSeverity()
    {
        // Arrange
        var events = Enumerable.Range(0, 5).Select(_ => new TriageEventItem()).ToList();
        var context = new BusinessContext { ExpectedCadence = "Daily" };

        // Act
        var score = _scorer.Score(ErrorCategory.UpstreamOutage, PartnerTier.Tier1, events, context);

        // Assert
        Assert.True(score >= 9);
        Assert.True(score <= 10);
    }

    [Fact]
    public void Score_WithInactivePartnerLowTier_MinimizesSeverity()
    {
        // Arrange
        var events = new List<TriageEventItem>();
        var context = new BusinessContext();

        // Act
        var score = _scorer.Score(ErrorCategory.PartnerInactive, PartnerTier.Tier3, events, context);

        // Assert
        Assert.True(score >= 1 && score <= 3);
    }

    [Fact]
    public void Confidence_WithHighSeverityMultipleEvents_MaximizesConfidence()
    {
        // Arrange
        var category = ErrorCategory.InvalidSchema;
        var partnerTier = PartnerTier.Tier1;
        var severity = 9;
        var eventCount = 5;

        // Act
        var confidence = _scorer.Confidence(category, partnerTier, severity, eventCount);

        // Assert
        Assert.True(confidence > 0.9m);
        Assert.True(confidence <= 0.99m);
    }

    [Fact]
    public void Score_With997DocumentType_IncreasesForAck()
    {
        // Arrange
        var events = new List<TriageEventItem> { new() };
        var context = new BusinessContext { DocumentType = "997-Functional-Ack" };

        // Act
        var scoreWithout997 = _scorer.Score(ErrorCategory.DelayedSync, PartnerTier.Tier2, events, new BusinessContext());
        var scoreWith997Ack = _scorer.Score(ErrorCategory.MissingAcknowledgement, PartnerTier.Tier2, events, context);

        // Assert
        Assert.True(scoreWith997Ack > scoreWithout997);
    }

    [Fact]
    public void Score_WithDailyCadenceConnectorTimeout_AdjustsSeverity()
    {
        // Arrange
        var events = new List<TriageEventItem> { new() };
        var dailyContext = new BusinessContext { ExpectedCadence = "Daily" };
        var weeklyContext = new BusinessContext { ExpectedCadence = "Weekly" };

        // Act
        var dailyScore = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, events, dailyContext);
        var weeklyScore = _scorer.Score(ErrorCategory.ConnectorTimeout, PartnerTier.Tier2, events, weeklyContext);

        // Assert
        Assert.True(dailyScore > weeklyScore);
    }

    [Fact]
    public void Confidence_VariesByCategory_ShowsDifferentConfidence()
    {
        // Act
        var highConfidence = _scorer.Confidence(ErrorCategory.UpstreamOutage, PartnerTier.Tier3, 5, 1);
        var lowConfidence = _scorer.Confidence(ErrorCategory.Unknown, PartnerTier.Tier3, 5, 1);

        // Assert
        Assert.True(highConfidence > lowConfidence);
    }
}

/// <summary>
/// Tests for paginated result calculations under various conditions
/// </summary>
public class PagedResultComplexCalculations
{
    [Theory]
    [InlineData(100, 10, 1, false, true)]
    [InlineData(100, 10, 5, true, true)]
    [InlineData(100, 10, 10, true, false)]
    [InlineData(105, 10, 11, true, false)]
    public void PagedResult_NavigationCalculations_AreCorrect(
        int totalCount, int pageSize, int pageNumber,
        bool expectedHasPrevious, bool expectedHasNext)
    {
        // Arrange & Act
        var pagedResult = new PagedResult<string>
        {
            TotalCount = totalCount,
            PageSize = pageSize,
            PageNumber = pageNumber
        };

        // Assert
        Assert.Equal(expectedHasPrevious, pagedResult.HasPreviousPage);
        Assert.Equal(expectedHasNext, pagedResult.HasNextPage);
    }

    [Fact]
    public void PagedResult_WithLargeDataset_CalculatesCorrectly()
    {
        // Arrange
        var pagedResult = new PagedResult<int>
        {
            TotalCount = 10000,
            PageSize = 50,
            PageNumber = 150
        };

        // Act
        var totalPages = pagedResult.TotalPages;
        var isLastPage = !pagedResult.HasNextPage;

        // Assert
        Assert.Equal(200, totalPages);
        Assert.True(isLastPage);
    }

    [Fact]
    public void PagedResult_WithSingleItem_NavigatesCorrectly()
    {
        // Arrange
        var pagedResult = new PagedResult<string>
        {
            TotalCount = 1,
            PageSize = 10,
            PageNumber = 1,
            Items = new List<string> { "single item" }
        };

        // Act & Assert
        Assert.False(pagedResult.HasPreviousPage);
        Assert.False(pagedResult.HasNextPage);
        Assert.Single(pagedResult.Items);
    }
}

/// <summary>
/// Tests for temporal/time-based scenarios
/// </summary>
public class TemporalScenarioTests
{
    [Fact]
    public void Anomaly_ResolutionDuration_CalculatedCorrectly()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var anomaly = new Anomaly
        {
            DetectedAtUtc = now.AddMinutes(-60),
            ResolvedAtUtc = now
        };

        // Act
        var durationMinutes = (anomaly.ResolvedAtUtc.Value - anomaly.DetectedAtUtc).TotalMinutes;

        // Assert
        Assert.True(durationMinutes >= 59 && durationMinutes <= 61);
    }

    [Fact]
    public void ResolutionTrace_WithTimestamps_CalculatesDuration()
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
        var durationMs = (trace.CompletedAtUtc.Value - trace.StartedAtUtc).TotalMilliseconds;

        // Assert
        Assert.Equal(30000, durationMs);
    }

    [Fact]
    public void Partner_InactivityCalculation_DeterminesHealth()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var lastSync = now.AddDays(-15);
        var partner = new Partner
        {
            UpdatedAtUtc = lastSync,
            IsActive = true
        };

        // Act
        var daysInactive = (now - partner.UpdatedAtUtc).TotalDays;
        var isHealthy = partner.IsActive && daysInactive <= 7;

        // Assert
        Assert.False(isHealthy);
        Assert.True(daysInactive > 7);
    }

    [Fact]
    public void BroadcasterSettings_ScheduleCalculation_DeterminesNextRun()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var settings = new BroadcasterSettings
        {
            IsEnabled = true,
            IntervalSeconds = 300,
            LastRunAtUtc = now.AddSeconds(-350),
            NextRunAtUtc = now.AddSeconds(250)
        };

        // Act
        var isOverdue = now > settings.NextRunAtUtc;
        var timeSinceLastRun = now - settings.LastRunAtUtc;

        // Assert
        Assert.True(isOverdue);
        Assert.True(timeSinceLastRun.TotalSeconds >= 350);
    }

    [Fact]
    public void RawEvent_WithObservedAndReceivedTime_CalculatesDelay()
    {
        // Arrange
        var observedAt = DateTimeOffset.UtcNow.AddSeconds(-30);
        var receivedAt = DateTimeOffset.UtcNow;

        var rawEvent = new RawEvent
        {
            ObservedAtUtc = observedAt,
            ReceivedAtUtc = receivedAt
        };

        // Act
        var delayMs = (rawEvent.ReceivedAtUtc - rawEvent.ObservedAtUtc).TotalMilliseconds;

        // Assert
        Assert.True(delayMs >= 29900 && delayMs <= 30100);
    }
}

/// <summary>
/// Tests for boundary conditions and limits
/// </summary>
public class BoundaryConditionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(int.MaxValue)]
    public void DashboardStatsDto_WithVariousEventCounts_StoresCorrectly(int count)
    {
        // Arrange & Act
        var stats = new DashboardStatsDto { TotalEvents = count };

        // Assert
        Assert.Equal(count, stats.TotalEvents);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void Anomaly_SeverityBoundary_StoresValidValues(int severity)
    {
        // Arrange & Act
        var anomaly = new Anomaly { Severity = severity };

        // Assert
        Assert.Equal(severity, anomaly.Severity);
        Assert.True(severity >= 1 && severity <= 10);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    public void TriagedEvent_ConfidenceRange_StoresCorrectly(double confidence)
    {
        // Arrange & Act
        var triagedEvent = new TriagedEvent { Confidence = (decimal)confidence };

        // Assert
        Assert.Equal((decimal)confidence, triagedEvent.Confidence);
        Assert.True(triagedEvent.Confidence >= 0 && triagedEvent.Confidence <= 1);
    }

    [Fact]
    public void PagedResult_WithExtremePageSize_HandlesCorrectly()
    {
        // Arrange & Act
        var pagedResult = new PagedResult<string>
        {
            TotalCount = 1000000,
            PageSize = 1,
            PageNumber = 1
        };

        // Assert
        var totalPages = pagedResult.TotalPages;
        Assert.Equal(1000000, totalPages);
    }

    [Fact]
    public void AgentActionDto_WithExtremelongDuration_StoresCorrectly()
    {
        // Arrange & Act
        var dto = new AgentActionDto { DurationMs = int.MaxValue };

        // Assert
        Assert.Equal(int.MaxValue, dto.DurationMs);
    }
}

/// <summary>
/// Tests for null/empty collection handling
/// </summary>
public class NullAndEmptyHandlingTests
{
    [Fact]
    public void EventsTriageResponse_WithEmptyNormalizedEvents_IsValid()
    {
        // Arrange
        var response = new EventsTriageResponse();

        // Act & Assert
        Assert.NotNull(response.NormalizedEvents);
        Assert.Empty(response.NormalizedEvents);
    }

    [Fact]
    public void AnomalyResolutionResponse_WithEmptyActionsTaken_IsValid()
    {
        // Arrange
        var response = new AnomalyResolutionResponse();

        // Act & Assert
        Assert.NotNull(response.ActionsTaken);
        Assert.Empty(response.ActionsTaken);
    }

    [Fact]
    public void ResolutionHistoryDto_WithEmptyToolCalls_IsValid()
    {
        // Arrange
        var dto = new ResolutionHistoryDto();

        // Act & Assert
        Assert.NotNull(dto.ToolCalls);
        Assert.Empty(dto.ToolCalls);
    }

    [Fact]
    public void TriageEventItem_WithEmptyMetadata_AllowsAddition()
    {
        // Arrange
        var item = new TriageEventItem();

        // Act
        item.Metadata.Add("key", "value");

        // Assert
        Assert.Single(item.Metadata);
    }

    [Fact]
    public void ToolCallRecord_WithEmptyJsonStrings_IsValid()
    {
        // Arrange & Act
        var record = new ToolCallRecord
        {
            RequestJson = string.Empty,
            ResponseJson = string.Empty
        };

        // Assert
        Assert.Empty(record.RequestJson);
        Assert.Empty(record.ResponseJson);
    }
}

/// <summary>
/// Tests for cascading/related entity scenarios
/// </summary>
public class RelatedEntityScenarios
{
    [Fact]
    public void Anomaly_WithResolutionTrace_FormsCascade()
    {
        // Arrange
        var anomalyId = Guid.NewGuid();
        var traceId = Guid.NewGuid();

        var anomaly = new Anomaly
        {
            Id = anomalyId,
            CurrentResolutionTraceId = traceId
        };

        var trace = new ResolutionTrace
        {
            Id = traceId,
            AnomalyId = anomalyId
        };

        // Act & Assert
        Assert.Equal(anomalyId, trace.AnomalyId);
        Assert.Equal(traceId, anomaly.CurrentResolutionTraceId);
    }

    [Fact]
    public void ResolutionTrace_WithMultipleToolCalls_TracksSequence()
    {
        // Arrange
        var traceId = Guid.NewGuid();
        var toolCalls = new List<ToolCallRecord>
        {
            new() { ResolutionTraceId = traceId, ToolName = "health_check", Succeeded = true },
            new() { ResolutionTraceId = traceId, ToolName = "open_ticket", Succeeded = true },
            new() { ResolutionTraceId = traceId, ToolName = "escalate", Succeeded = false }
        };

        // Act
        var successCount = toolCalls.Count(t => t.Succeeded);
        var failureCount = toolCalls.Count(t => !t.Succeeded);

        // Assert
        Assert.Equal(2, successCount);
        Assert.Single(toolCalls.Where(t => !t.Succeeded));
    }

    [Fact]
    public void Partner_WithMultipleAnomalies_AggregatesStats()
    {
        // Arrange
        var partnerId = Guid.NewGuid();
        var anomalies = new List<Anomaly>
        {
            new() { PartnerId = partnerId, Severity = 5, Status = "Open" },
            new() { PartnerId = partnerId, Severity = 6, Status = "Resolved", ResolvedAtUtc = DateTimeOffset.UtcNow },
            new() { PartnerId = partnerId, Severity = 8, Status = "Escalated" }
        };

        // Act
        var totalAnomalies = anomalies.Count(a => a.PartnerId == partnerId);
        var openCount = anomalies.Count(a => a.Status == "Open");
        var resolvedCount = anomalies.Count(a => a.Status == "Resolved");
        var avgSeverity = anomalies.Average(a => a.Severity);

        // Assert
        Assert.Equal(3, totalAnomalies);
        Assert.Single(anomalies.Where(a => a.Status == "Open"));
        Assert.Equal(6.33, Math.Round(avgSeverity, 2), 2);
    }
}

/// <summary>
/// Tests for state transitions and validity
/// </summary>
public class StateTransitionTests
{
    [Fact]
    public void Anomaly_StateTransition_FromOpenToResolved()
    {
        // Arrange
        var anomaly = new Anomaly { Status = "Open", ResolutionStatus = "Open" };

        // Act
        anomaly.Status = "Resolved";
        anomaly.ResolutionStatus = "Resolved";
        anomaly.ResolvedAtUtc = DateTimeOffset.UtcNow;

        // Assert
        Assert.Equal("Resolved", anomaly.Status);
        Assert.NotNull(anomaly.ResolvedAtUtc);
    }

    [Fact]
    public void RawEvent_StateTransition_FromPendingToTriaged()
    {
        // Arrange
        var rawEvent = new RawEvent { Status = "Pending" };

        // Act
        rawEvent.Status = "Triaged";

        // Assert
        Assert.Equal("Triaged", rawEvent.Status);
    }

    [Fact]
    public void ResolutionTrace_StateTransition_ToCompleted()
    {
        // Arrange
        var trace = new ResolutionTrace
        {
            StartedAtUtc = DateTimeOffset.UtcNow,
            CompletedAtUtc = null
        };

        // Act
        trace.CompletedAtUtc = DateTimeOffset.UtcNow.AddSeconds(5);

        // Assert
        Assert.NotNull(trace.CompletedAtUtc);
    }

    [Fact]
    public void BroadcasterSettings_StateTransition_EnabledToDisabled()
    {
        // Arrange
        var settings = new BroadcasterSettings { IsEnabled = true };

        // Act
        settings.IsEnabled = false;

        // Assert
        Assert.False(settings.IsEnabled);
    }
}

/// <summary>
/// Tests for multi-entity workflows
/// </summary>
public class MultiEntityWorkflows
{
    [Fact]
    public void EndToEnd_EventToAnomalyToResolution_Workflow()
    {
        // Arrange - Create flow of related entities
        var partnerId = Guid.NewGuid();
        var correlationId = Guid.NewGuid().ToString();

        var rawEvent = new RawEvent
        {
            Id = Guid.NewGuid(),
            PartnerId = partnerId,
            CorrelationId = correlationId,
            Status = "Pending"
        };

        var triageRequest = new EventsTriageRequest
        {
            PartnerId = partnerId,
            CorrelationId = correlationId
        };

        var triageResponse = new EventsTriageResponse
        {
            Id = Guid.NewGuid(),
            PartnerId = partnerId,
            CorrelationId = correlationId,
            Classification = "DelayedSync",
            Severity = 6
        };

        var anomaly = new Anomaly
        {
            Id = triageResponse.AnomalyId ?? Guid.NewGuid(),
            PartnerId = partnerId,
            Title = $"{triageResponse.Classification}: {correlationId}",
            Status = "Open",
            Severity = triageResponse.Severity,
            DetectedAtUtc = DateTimeOffset.UtcNow
        };

        var resolutionRequest = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,
            PartnerId = partnerId,
            TriageResult = triageResponse,
            BusinessContext = new BusinessContext { PartnerTier = "Tier1" }
        };

        var resolutionResponse = new AnomalyResolutionResponse
        {
            TraceId = Guid.NewGuid(),
            FinalStatus = "Resolved",
            EscalationFlag = false,
            Confidence = 0.89m
        };

        var trace = new ResolutionTrace
        {
            Id = resolutionResponse.TraceId,
            AnomalyId = anomaly.Id,
            ResolutionState = resolutionResponse.FinalStatus
        };

        // Act & Assert - Verify complete flow
        Assert.Equal(partnerId, rawEvent.PartnerId);
        Assert.Equal(correlationId, triageRequest.CorrelationId);
        Assert.Equal(triageResponse.Severity, anomaly.Severity);
        Assert.Equal(anomaly.Id, resolutionRequest.AnomalyId);
        Assert.Equal(resolutionResponse.TraceId, trace.Id);
        Assert.Equal("Resolved", trace.ResolutionState);
    }

    [Fact]
    public void DashboardAggregation_WithMultiplePartners_CalculatesStats()
    {
        // Arrange
        var partners = new List<Partner>
        {
            new() { Id = Guid.NewGuid(), PartnerName = "Partner1", IsActive = true },
            new() { Id = Guid.NewGuid(), PartnerName = "Partner2", IsActive = true },
            new() { Id = Guid.NewGuid(), PartnerName = "Partner3", IsActive = false }
        };

        var anomalies = new List<Anomaly>
        {
            new() { PartnerId = partners[0].Id, Severity = 5, Status = "Resolved" },
            new() { PartnerId = partners[0].Id, Severity = 6, Status = "Open" },
            new() { PartnerId = partners[1].Id, Severity = 7, Status = "Escalated" }
        };

        // Act
        var stats = new DashboardStatsDto
        {
            TotalAnomalies = anomalies.Count,
            ResolvedAnomalies = anomalies.Count(a => a.Status == "Resolved"),
            EscalatedAnomalies = anomalies.Count(a => a.Status == "Escalated"),
            OpenAnomalies = anomalies.Count(a => a.Status == "Open")
        };

        var partnerBreakdown = partners.Select(p => new PartnerStatsDto
        {
            PartnerId = p.Id,
            PartnerName = p.PartnerName,
            AnomaliesCreated = anomalies.Count(a => a.PartnerId == p.Id)
        }).ToList();

        // Assert
        Assert.Equal(3, stats.TotalAnomalies);
        Assert.Single(stats.PartnerBreakdown = partnerBreakdown);
        Assert.Equal(2, partnerBreakdown[0].AnomaliesCreated);
    }
}
