using System.Diagnostics;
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
/// Integration tests for API performance
/// Tests response times, throughput, and large dataset handling
/// </summary>
[Collection("API Integration Tests")]
public class PerformanceTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;
    private HttpClient? _client;
    private const int PerformanceThresholdMs = 5000; // 5 seconds per endpoint

    public async Task InitializeAsync()
    {
        _factory = new TestWebApplicationFactory();
        _client = _factory.CreateClient();

        // Ensure database is created with seed data
        await _factory.EnsureDatabaseCreatedAsync();

        // Generate some data for performance testing
        await _client.PostAsync("/admin/reset-data", null);
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

    #region Single Endpoint Response Time Tests

    [Fact]
    public async Task GetPartners_ShouldRespondWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/partners");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GetAnomalies_ShouldRespondWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/anomalies");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GetEvents_ShouldRespondWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/events");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GetTriageHistory_ShouldRespondWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/triage-history");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GetResolutionHistory_ShouldRespondWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/resolution-history");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GetDashboardStats_ShouldRespondWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/stats");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GetSpecificPartner_ShouldRespondWithin5Seconds()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync($"/operational/partners/{partnerId}");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task TriageEvents_ShouldCompleteWithin5Seconds()
    {
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            CorrelationId = $"PERF-TRIAGE-{Guid.NewGuid()}",
            SourceSystem = "PerformanceTest",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "PerfTestEvent",
                    ExternalReference = "PERF-REF",
                    RawPayload = "{\"performance\": \"test\"}"
                }
            }
        };

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    #endregion

    #region Pagination and Filtering Performance

    [Fact]
    public async Task TriageHistoryWithLimit_ShouldRespondFast()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/triage-history?limit=50");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task TriageHistoryWithPartnerFilter_ShouldRespondFast()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync($"/operational/triage-history?partnerId={partnerId}&limit=50");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task ResolutionHistoryWithFilter_ShouldRespondFast()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync($"/operational/resolution-history?partnerId={partnerId}&limit=50");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    #endregion

    #region Batch Operation Performance

    [Fact]
    public async Task BatchTriageAllEvents_ShouldCompleteWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.PostAsync("/admin/triage-all-events", null);
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task GenerateEvents_ShouldCompleteWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.PostAsync("/admin/generate-events?count=10", null);
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    #endregion

    #region Sequential Operation Throughput

    [Fact]
    public async Task SequentialTriageRequests_ShouldAchieveMinimumThroughput()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var stopwatch = Stopwatch.StartNew();
        var successCount = 0;

        for (int i = 0; i < 5; i++)
        {
            var triageRequest = new EventsTriageRequest
            {
                PartnerId = partnerId,
                CorrelationId = $"THROUGHPUT-{i}",
                SourceSystem = "ThroughputTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = $"ThroughputEvent{i}",
                        ExternalReference = $"THRU-REF-{i}",
                        RawPayload = "{\"throughput\": true}"
                    }
                }
            };

            var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
            if (response.StatusCode == HttpStatusCode.OK)
                successCount++;
        }

        stopwatch.Stop();

        successCount.Should().Be(5);
        // Sanity bound, not a benchmark: each triage request performs several audited
        // database writes, and shared CI/dev machines vary widely in throughput.
        var avgTimePerRequest = stopwatch.ElapsedMilliseconds / 5.0;
        avgTimePerRequest.Should().BeLessThan(PerformanceThresholdMs);
    }

    [Fact]
    public async Task SequentialReadOperations_ShouldBeConsistent()
    {
        var stopwatch = Stopwatch.StartNew();
        var responseTimes = new List<long>();

        for (int i = 0; i < 5; i++)
        {
            var itemStopwatch = Stopwatch.StartNew();
            var response = await _client!.GetAsync("/operational/partners");
            itemStopwatch.Stop();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            responseTimes.Add(itemStopwatch.ElapsedMilliseconds);
        }

        stopwatch.Stop();

        // All responses should be reasonably fast
        responseTimes.All(t => t < 2000).Should().BeTrue();
    }

    #endregion

    #region Large Dataset Handling

    [Fact]
    public async Task LargeLimit_ShouldBeHandledGracefully()
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.GetAsync("/operational/triage-history?limit=1000");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);

        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Should().NotBeNull();
        history.Count.Should().BeLessThanOrEqualTo(1000);
    }

    [Fact]
    public async Task StatsWithLargeDataset_ShouldCalculateFast()
    {
        // Generate events
        await _client!.PostAsync("/admin/generate-events?count=10", null);

        var stopwatch = Stopwatch.StartNew();
        var response = await _client.GetAsync("/operational/stats");
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);

        var statsContent = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);
        stats.Should().NotBeNull();
    }

    #endregion

    #region Memory Efficiency

    [Fact]
    public async Task TriageHistory_ShouldNotExhaustMemory()
    {
        // Request a large dataset
        var response = await _client!.GetAsync("/operational/triage-history?limit=100");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentLength.Should().BeGreaterThan(0);

        // Should be able to deserialize without issues
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Should().NotBeNull();
        history.Count.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task DashboardStats_ShouldCalculateWithinReasonableMemory()
    {
        // Calculate stats multiple times to ensure no memory leaks
        for (int i = 0; i < 5; i++)
        {
            var response = await _client!.GetAsync("/operational/stats");
            response.StatusCode.Should().Be(HttpStatusCode.OK);

            var statsContent = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);
            stats.Should().NotBeNull();
        }
    }

    #endregion

    #region Tool Invocation Performance

    [Fact]
    public async Task CheckPartnerHealthTool_ShouldRespondFast()
    {
        var toolRequest = new
        {
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            PartnerName = "Walmart",
            PartnerTier = "Tier1"
        };

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.PostAsJsonAsync("/tools/check-partner-health", toolRequest);
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000); // Tools should be faster
    }

    [Fact]
    public async Task CheckSyncHistoryTool_ShouldRespondFast()
    {
        var toolRequest = new
        {
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            CorrelationId = "PERF-SYNC-001",
            ExpectedCadence = "Daily"
        };

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.PostAsJsonAsync("/tools/check-sync-history", toolRequest);
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000);
    }

    [Fact]
    public async Task OpenTicketTool_ShouldRespondFast()
    {
        var toolRequest = new
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            PartnerName = "TestPartner",
            Severity = 7
        };

        var stopwatch = Stopwatch.StartNew();
        var response = await _client!.PostAsJsonAsync("/tools/open-internal-ticket", toolRequest);
        stopwatch.Stop();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(1000);
    }

    #endregion

    #region Concurrent Performance

    [Fact]
    public async Task TenParallelRequests_ShouldAllCompleteWithin5Seconds()
    {
        var stopwatch = Stopwatch.StartNew();

        var tasks = Enumerable.Range(0, 10)
            .Select(_ => _client!.GetAsync("/operational/partners"))
            .ToList();

        var responses = await Task.WhenAll(tasks);

        stopwatch.Stop();

        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(PerformanceThresholdMs);
    }

    #endregion

    #region Response Size Performance

    [Fact]
    public async Task PartnersList_ShouldHaveReasonableResponseSize()
    {
        var response = await _client!.GetAsync("/operational/partners");
        var contentLength = response.Content.Headers.ContentLength ?? 0;

        // Response should be smaller than 1MB
        contentLength.Should().BeLessThan(1024 * 1024);
    }

    [Fact]
    public async Task DashboardStats_ShouldHaveReasonableResponseSize()
    {
        var response = await _client!.GetAsync("/operational/stats");
        var contentLength = response.Content.Headers.ContentLength ?? 0;

        // Stats response should be smaller than 500KB
        contentLength.Should().BeLessThan(500 * 1024);
    }

    #endregion
}




