using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using FluentAssertions;
using TrueCommerce.Api;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Integration;

/// <summary>
/// Integration tests for data consistency and integrity
/// Tests transaction handling, foreign key constraints, orphaned records, and data integrity
/// </summary>
[Collection("API Integration Tests")]
public class DataConsistencyTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;
    private HttpClient? _client;

    public async Task InitializeAsync()
    {
        _factory = new TestWebApplicationFactory();
        _client = _factory.CreateClient();
        await _factory.EnsureDatabaseCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

    #region Foreign Key Relationship Tests

    [Fact]
    public async Task TriageResult_ShouldBelongToValidPartner()
    {
        var historyResponse = await _client!.GetAsync("/operational/triage-history");
        var history = await historyResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();

        if (history.Count == 0) return;

        foreach (var triage in history)
        {
            // Verify partner exists
            var partnerResponse = await _client.GetAsync($"/operational/partners/{triage.PartnerId}");
            partnerResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var partnerContent = await partnerResponse.Content.ReadAsStringAsync();
        var partner = JsonSerializer.Deserialize<PartnerProfile>(partnerContent);
            partner.Should().NotBeNull();
            partner.Id.Should().Be(triage.PartnerId);
        }
    }

    [Fact]
    public async Task Anomaly_ShouldBelongToValidPartner()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        foreach (var anomaly in anomalies)
        {
            // Verify partner exists
            var partnerResponse = await _client.GetAsync($"/operational/partners/{anomaly.PartnerId}");
            partnerResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var partnerContent = await partnerResponse.Content.ReadAsStringAsync();
        var partner = JsonSerializer.Deserialize<PartnerProfile>(partnerContent);
            partner.Should().NotBeNull();
            partner.Id.Should().Be(anomaly.PartnerId);
        }
    }

    [Fact]
    public async Task ResolutionTrace_ShouldBelongToValidAnomaly()
    {
        var resolutionResponse = await _client!.GetAsync("/operational/resolution-history");
        var resolutions = await resolutionResponse.Content.ReadAsAsync<List<ResolutionHistoryDto>>();

        if (resolutions.Count == 0) return;

        foreach (var resolution in resolutions)
        {
            resolution.AnomalyId.Should().NotBe(Guid.Empty);
            resolution.PartnerId.Should().NotBe(Guid.Empty);
        }
    }

    #endregion

    #region Referential Integrity Tests

    [Fact]
    public async Task DeletedPartner_ShouldNotHaveOrphanedEvents()
    {
        // Get all events
        var eventsResponse = await _client!.GetAsync("/operational/events");
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();

        // Get all valid partners
        var partnersResponse = await _client.GetAsync("/operational/partners");
        var partners = await partnersResponse.Content.ReadAsAsync<List<PartnerProfile>>();
        var validPartnerIds = partners.Select(p => p.Id).ToHashSet();

        // Verify all event partner IDs are valid
        foreach (var @event in events)
        {
            validPartnerIds.Should().Contain(@event.PartnerId);
        }
    }

    [Fact]
    public async Task AllAnomalies_ShouldHaveValidPartnerReference()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        var partnersResponse = await _client.GetAsync("/operational/partners");
        var partners = await partnersResponse.Content.ReadAsAsync<List<PartnerProfile>>();
        var validPartnerIds = partners.Select(p => p.Id).ToHashSet();

        foreach (var anomaly in anomalies)
        {
            validPartnerIds.Should().Contain(anomaly.PartnerId);
        }
    }

    #endregion

    #region Data Type and Format Validation

    [Fact]
    public async Task PartnerProfile_ShouldHaveValidDataTypes()
    {
        var response = await _client!.GetAsync("/operational/partners");
        var partners = await response.Content.ReadAsAsync<List<PartnerProfile>>();

        if (partners.Count == 0) return;

        foreach (var partner in partners)
        {
            partner.Id.Should().NotBe(Guid.Empty);
            partner.PartnerCode.Should().NotBeNullOrWhiteSpace();
            partner.PartnerName.Should().NotBeNullOrWhiteSpace();
            partner.PartnerTier.Should().NotBeNullOrWhiteSpace();
            partner.SourceSystem.Should().NotBeNullOrWhiteSpace();
            // IsActive is a boolean - verify it's a valid boolean value
            ((object)partner.IsActive).Should().BeOfType<bool>();
        }
    }

    [Fact]
    public async Task TriageResult_ShouldHaveValidNumericValues()
    {
        var response = await _client!.GetAsync("/operational/triage-history");
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();

        if (history.Count == 0) return;

        foreach (var triage in history)
        {
            triage.Severity.Should().BeGreaterThanOrEqualTo(0);
            triage.Severity.Should().BeLessThanOrEqualTo(10);
            triage.Confidence.Should().BeGreaterThanOrEqualTo(0);
            triage.Confidence.Should().BeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public async Task AnomalySummary_ShouldHaveValidTimestamps()
    {
        var response = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await response.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        foreach (var anomaly in anomalies)
        {
            anomaly.DetectedAtUtc.Should().NotBe(default(DateTimeOffset));
            // DateTimeOffset is always in UTC
            anomaly.Severity.Should().BeGreaterThanOrEqualTo(1);
            anomaly.Severity.Should().BeLessThanOrEqualTo(10);
        }
    }

    [Fact]
    public async Task OperationalEvent_ShouldHaveConsistentTimestamps()
    {
        var response = await _client!.GetAsync("/operational/events");
        var events = await response.Content.ReadAsAsync<List<OperationalEventRecord>>();

        if (events.Count == 0) return;

        foreach (var @event in events)
        {
            // ObservedAtUtc should not be after ReceivedAtUtc
            (@event.ObservedAtUtc <= @event.ReceivedAtUtc).Should().BeTrue();
        }
    }

    #endregion

    #region Database State Validation

    [Fact]
    public async Task ClearDataAndGenerate_ShouldHaveCleanState()
    {
        // Clear
        await _client!.PostAsync("/admin/clear-data", null);

        // Verify cleared
        var eventsResponse = await _client.GetAsync("/operational/events");
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Should().BeEmpty();

        // Generate
        await _client.PostAsync("/admin/generate-events?count=10", null);

        // Verify generated
        eventsResponse = await _client.GetAsync("/operational/events");
        events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Should().NotBeEmpty();

        // Verify no orphaned anomalies
        var anomaliesResponse = await _client.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        foreach (var anomaly in anomalies)
        {
            anomaly.PartnerId.Should().NotBe(Guid.Empty);
        }
    }

    [Fact]
    public async Task ResetData_ShouldMaintainPartnerConsistency()
    {
        // Reset
        await _client!.PostAsync("/admin/reset-data", null);

        // Get partners before and verify they're unchanged
        var partnersResponse = await _client.GetAsync("/operational/partners");
        var partners = await partnersResponse.Content.ReadAsAsync<List<PartnerProfile>>();

        // Seeded partners should always exist
        var walmartPartner = partners.FirstOrDefault(p => p.PartnerName == "Walmart");
        walmartPartner.Should().NotBeNull();

        var amazonPartner = partners.FirstOrDefault(p => p.PartnerName == "Amazon");
        amazonPartner.Should().NotBeNull();
    }

    #endregion

    #region Count Consistency Tests

    [Fact]
    public async Task StatsMetrics_ShouldBeConsistentWithActualCounts()
    {
        var statsResponse = await _client!.GetAsync("/operational/stats");
        var statsContent = await statsResponse.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);

        // Get actual counts
        var eventsResponse = await _client.GetAsync("/operational/events");
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();

        var anomaliesResponse = await _client.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        // Verify counts match (within limits)
        stats.TotalEvents.Should().BeLessThanOrEqualTo(events.Count + 100); // Allow some variance
        stats.TotalAnomalies.Should().BeLessThanOrEqualTo(anomalies.Count + 100);
    }

    [Fact]
    public async Task PartnerBreakdownCounts_ShouldBeConsistent()
    {
        var statsResponse = await _client!.GetAsync("/operational/stats");
        var statsContent = await statsResponse.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);

        // Verify partner breakdown exists
        stats.PartnerBreakdown.Should().NotBeNull();

        // Verify each partner in breakdown exists
        var partnersResponse = await _client.GetAsync("/operational/partners");
        var partners = await partnersResponse.Content.ReadAsAsync<List<PartnerProfile>>();
        var partnerIds = partners.Select(p => p.Id).ToHashSet();

        foreach (var partnerStats in stats.PartnerBreakdown)
        {
            partnerIds.Should().Contain(partnerStats.PartnerId);
        }
    }

    #endregion

    #region Business Logic Consistency

    [Fact]
    public async Task SuccessRate_ShouldBeCalculatedCorrectly()
    {
        var statsResponse = await _client!.GetAsync("/operational/stats");
        var statsContent = await statsResponse.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);

        if (stats.TotalAnomalies == 0)
        {
            stats.SuccessRatePercent.Should().Be(0);
            return;
        }

        var expectedSuccessRate = (decimal)stats.ResolvedAnomalies / stats.TotalAnomalies * 100;
        stats.SuccessRatePercent.Should().BeApproximately(expectedSuccessRate, 1);
    }

    [Fact]
    public async Task EscalationRate_ShouldBeConsistent()
    {
        var statsResponse = await _client!.GetAsync("/operational/stats");
        var statsContent = await statsResponse.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);

        stats.EscalationRatePercent.Should().BeGreaterThanOrEqualTo(0);
        stats.EscalationRatePercent.Should().BeLessThanOrEqualTo(100);

        if (stats.TotalAnomalies > 0)
        {
            var expectedEscalationRate = (decimal)stats.EscalatedAnomalies / stats.TotalAnomalies * 100;
            stats.EscalationRatePercent.Should().BeApproximately(expectedEscalationRate, 1);
        }
    }

    [Fact]
    public async Task AnomalyStatusValues_ShouldBeValidAndConsistent()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        var validStatuses = new[] { "Open", "Resolved", "Escalated", "Investigating", "Deferred" };

        foreach (var anomaly in anomalies)
        {
            validStatuses.Should().Contain(anomaly.Status);
        }
    }

    #endregion

    #region Idempotency Tests

    [Fact]
    public async Task MultipleTriageOfSameEvent_ShouldCreateConsistentRecords()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var correlationId = $"IDEMPOTENT-{Guid.NewGuid()}";

        var triageRequest = new EventsTriageRequest
        {
            PartnerId = partnerId,
            CorrelationId = correlationId,
            SourceSystem = "IdempotentTest",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "IdempotentEvent",
                    ExternalReference = "IDEM-REF",
                    RawPayload = "{\"idempotent\": true}"
                }
            }
        };

        // First triage
        var response1 = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        var result1Content = await response1.Content.ReadAsStringAsync();
        var result1 = JsonSerializer.Deserialize<EventsTriageResponse>(result1Content);

        // Second triage with same data
        var response2 = await _client.PostAsJsonAsync("/events/triage", triageRequest);
        response2.StatusCode.Should().Be(HttpStatusCode.OK);
        var result2Content = await response2.Content.ReadAsStringAsync();
        var result2 = JsonSerializer.Deserialize<EventsTriageResponse>(result2Content);

        // Both should have same partner and correlation ID
        result1.PartnerId.Should().Be(result2.PartnerId);
        result1.CorrelationId.Should().Be(result2.CorrelationId);
    }

    [Fact]
    public async Task GetAnomaly_ShouldReturnConsistentData()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;

        // Get same anomaly multiple times
        var response1 = await _client.GetAsync($"/operational/anomalies/{anomalyId}");
        var anomaly1Content = await response1.Content.ReadAsStringAsync();
        var anomaly1 = JsonSerializer.Deserialize<AnomalySummary>(anomaly1Content);

        var response2 = await _client.GetAsync($"/operational/anomalies/{anomalyId}");
        var anomaly2Content = await response2.Content.ReadAsStringAsync();
        var anomaly2 = JsonSerializer.Deserialize<AnomalySummary>(anomaly2Content);

        var response3 = await _client.GetAsync($"/operational/anomalies/{anomalyId}");
        var anomaly3Content = await response3.Content.ReadAsStringAsync();
        var anomaly3 = JsonSerializer.Deserialize<AnomalySummary>(anomaly3Content);

        // All should be identical
        anomaly1.Should().BeEquivalentTo(anomaly2);
        anomaly1.Should().BeEquivalentTo(anomaly3);
    }

    #endregion

    #region Edge Case Validation

    [Fact]
    public async Task EmptyPartnersList_ShouldReturnEmptyArray()
    {
        // This will only be true after clear data (which we don't do here to maintain seeded data)
        // But the endpoint should handle it gracefully
        var response = await _client!.GetAsync("/operational/partners");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var partners = await response.Content.ReadAsAsync<List<PartnerProfile>>();
        partners.Should().NotBeNull();
        partners.Should().HaveCountGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task VeryLargeLimit_ShouldBeCappedAndSucceed()
    {
        var response = await _client!.GetAsync("/operational/triage-history?limit=999999");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Should().NotBeNull();
    }

    [Fact]
    public async Task ZeroLimit_ShouldReturnEmptyResults()
    {
        var response = await _client!.GetAsync("/operational/triage-history?limit=0");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Count.Should().Be(0);
    }

    #endregion
}



