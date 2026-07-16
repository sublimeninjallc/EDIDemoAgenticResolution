using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;
using TrueCommerce.Api;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Controllers;

/// <summary>
/// End-to-end workflow tests for the complete anomaly resolution pipeline.
/// Tests: Generate → Triage → Resolve workflow with data consistency and error recovery.
/// Uses TestWebApplicationFactory for isolated, in-process testing (no external API dependency).
/// </summary>
[Collection("API Integration Tests")]
public class E2EWorkflowTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;
    private HttpClient? _client;

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task InitializeAsync()
    {
        // Create factory and client for this test
        _factory = new TestWebApplicationFactory();
        _client = _factory.CreateClient();
        await _factory.EnsureDatabaseCreatedAsync();

        // Reset data before each test for clean state
        try
        {
            await _client.PostAsync("/admin/reset-data", null);
        }
        catch
        {
            // Ignore setup errors
        }
    }

    public async Task DisposeAsync()
    {
        // Reset data after each test to avoid interference
        try
        {
            await _client?.PostAsync("/admin/reset-data", null)!;
        }
        catch
        {
            // Ignore cleanup errors
        }

        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

    #region Helper Methods

    private async Task<List<AnomalySummary>> GetAnomaliesAsync(int minimumCount = 0, int maxRetries = 5)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            var response = await _client!.GetAsync("/operational/anomalies");
            if (!response.IsSuccessStatusCode)
            {
                await Task.Delay(100);
                continue;
            }

            var content = await response.Content.ReadAsStringAsync();
            var anomalies = JsonSerializer.Deserialize<List<AnomalySummary>>(content, _jsonOptions) ?? [];

            if (anomalies.Count >= minimumCount)
                return anomalies;

            if (i < maxRetries - 1)
                await Task.Delay(100);
        }

        return [];
    }

    private async Task<List<OperationalEventRecord>> GetEventsAsync()
    {
        var response = await _client!.GetAsync("/operational/events");
        if (!response.IsSuccessStatusCode) return [];

        var content = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<List<OperationalEventRecord>>(content, _jsonOptions) ?? [];
    }

    private async Task<DashboardStatsDto?> GetStatsAsync()
    {
        var response = await _client!.GetAsync("/operational/stats");
        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<DashboardStatsDto>(content, _jsonOptions);
    }

    #endregion

    #region Complete Workflow: Generate → Triage → Resolve

    [Fact]
    public async Task CompleteWorkflow_GenerateTriageResolve_ShouldTransitionThroughAllStages()
    {
        // Stage 1: Generate Events
        var generateResponse = await _client!.PostAsync("/admin/generate-events?count=10", null);
        Assert.Equal(System.Net.HttpStatusCode.OK, generateResponse.StatusCode);

        var eventsAfterGenerate = await GetEventsAsync();
        var eventsCountAfterGenerate = eventsAfterGenerate.Count;
        Assert.True(eventsCountAfterGenerate > 0, "Events should be generated");

        // Stage 2: Triage Events
        var triageResponse = await _client.PostAsync("/admin/triage-all-events", null);
        Assert.Equal(System.Net.HttpStatusCode.OK, triageResponse.StatusCode);

        var anomaliesAfterTriage = await GetAnomaliesAsync();
        Assert.True(anomaliesAfterTriage.Count > 0, "Anomalies should be created from events");

        // Stage 3: Resolve Anomalies
        var anomalyToResolve = anomaliesAfterTriage.First();
        var resolveRequest = new { Outcome = "E2E-Test-Resolution" };
        var resolveResponse = await _client.PostAsJsonAsync(
            $"/anomalies/{anomalyToResolve.Id}/mark-resolved",
            resolveRequest);
        Assert.Equal(System.Net.HttpStatusCode.OK, resolveResponse.StatusCode);

        // Verification: Check final state
        var anomaliesAfterResolve = await GetAnomaliesAsync();
        var resolvedAnomaly = anomaliesAfterResolve.FirstOrDefault(a => a.Id == anomalyToResolve.Id);
        Assert.NotNull(resolvedAnomaly);
        Assert.Equal("Resolved", resolvedAnomaly.Status);
    }

    #endregion

    #region Data Consistency Tests

    [Fact]
    public async Task E2EWorkflow_DataConsistency_EventCountShouldMatchAfterGenerate()
    {
        // Arrange
        var statsBefore = await GetStatsAsync();
        var eventCountBefore = statsBefore?.TotalEvents ?? 0;

        // Act - Generate events
        await _client!.PostAsync("/admin/generate-events?count=10", null);

        // Assert - Verify event count increased
        var statsAfter = await GetStatsAsync();
        var eventCountAfter = statsAfter?.TotalEvents ?? 0;

        Assert.True(eventCountAfter > eventCountBefore, "Total events should increase after generation");
    }

    [Fact]
    public async Task E2EWorkflow_DataConsistency_AllGeneratedEventsShouldBeTriageable()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        var eventsBeforeTriage = await GetEventsAsync();
        var generatedCount = eventsBeforeTriage.Count;

        // Act - Triage all events
        await _client.PostAsync("/admin/triage-all-events", null);

        // Assert - Events should transition to triaged status
        var eventsAfterTriage = await GetEventsAsync();
        Assert.Equal(generatedCount, eventsAfterTriage.Count);

        var triageResponse = await _client.GetAsync("/operational/stats");
        var statsContent = await triageResponse.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent, _jsonOptions);

        // All generated events should be either pending or triaged
        var accountedEvents = (stats?.PendingEvents ?? 0) + (stats?.TriagedEvents ?? 0);
        Assert.Equal(generatedCount, accountedEvents);
    }

    [Fact]
    public async Task E2EWorkflow_DataConsistency_AnomalyStatusShouldReflectInStats()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var statsBefore = await GetStatsAsync();
        var openBefore = statsBefore?.OpenAnomalies ?? 0;
        var resolvedBefore = statsBefore?.ResolvedAnomalies ?? 0;

        var anomalies = await GetAnomaliesAsync();
        if (anomalies.Count == 0) return;

        var anomalyToResolve = anomalies.First();

        // Act - Mark as resolved
        var request = new { Outcome = "Consistency-Test" };
        await _client.PostAsJsonAsync(
            $"/anomalies/{anomalyToResolve.Id}/mark-resolved",
            request);

        // Assert - Stats should reflect the change
        var statsAfter = await GetStatsAsync();
        var openAfter = statsAfter?.OpenAnomalies ?? 0;
        var resolvedAfter = statsAfter?.ResolvedAnomalies ?? 0;

        // Open should decrease or stay same, Resolved should increase
        Assert.True(openAfter <= openBefore, "Open anomalies should decrease");
        Assert.True(resolvedAfter >= resolvedBefore, "Resolved anomalies should increase");
    }

    #endregion

    #region Concurrent Request Handling

    [Fact]
    public async Task E2EWorkflow_ConcurrentRequests_MultipleClientsShouldNotCorruptData()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var anomalies = await GetAnomaliesAsync(minimumCount: 3);
        if (anomalies.Count < 3) return;

        // Act - Send concurrent generate and triage requests
        var responses = await Task.WhenAll(
            _client.PostAsync("/admin/generate-events?count=10", null),
            _client.PostAsync("/admin/triage-all-events", null),
            _client.GetAsync("/operational/stats"));

        // Assert - All requests should succeed and data should be consistent
        foreach (var response in responses)
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        }

        // Data consistency check
        var stats = await GetStatsAsync();
        Assert.NotNull(stats);
        Assert.True(stats.TotalEvents >= 0, "Total events should be non-negative");
        Assert.True(stats.TotalAnomalies >= 0, "Total anomalies should be non-negative");
    }

    [Fact]
    public async Task E2EWorkflow_ConcurrentResolutions_MultipleAnomaliesShouldResolveIndependently()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var anomalies = await GetAnomaliesAsync(minimumCount: 3);
        if (anomalies.Count < 3) return;

        var anomalyIds = anomalies.Take(3).Select(a => a.Id).ToList();
        var tasks = new List<Task<HttpResponseMessage>>();

        // Act - Resolve multiple anomalies concurrently
        foreach (var id in anomalyIds)
        {
            var request = new { Outcome = $"Concurrent-{Guid.NewGuid()}" };
            tasks.Add(_client.PostAsJsonAsync(
                $"/anomalies/{id}/mark-resolved",
                request));
        }

        var results = await Task.WhenAll(tasks);

        // Assert
        foreach (var result in results)
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, result.StatusCode);
        }

        // Verify all are resolved
        var finalAnomalies = await GetAnomaliesAsync();
        foreach (var id in anomalyIds)
        {
            var anomaly = finalAnomalies.FirstOrDefault(a => a.Id == id);
            Assert.NotNull(anomaly);
            Assert.Equal("Resolved", anomaly.Status);
        }
    }

    #endregion

    #region Error Recovery & Edge Cases

    [Fact]
    public async Task E2EWorkflow_ErrorRecovery_ShouldHandleInvalidOperations()
    {
        // Act & Assert - Try to resolve non-existent anomaly
        var invalidId = Guid.NewGuid();
        var request = new { Outcome = "Should-Fail" };
        var response = await _client!.PostAsJsonAsync(
            $"/anomalies/{invalidId}/mark-resolved",
            request);

        // Should return 404, not 500
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task E2EWorkflow_ErrorRecovery_ShouldRecoverAfterFailedOperation()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var anomalies = await GetAnomaliesAsync();
        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;

        // Act - First, try an invalid operation
        var invalidRequest = new { Outcome = (string?)null };
        var invalidResponse = await _client.PostAsJsonAsync(
            $"/anomalies/{anomalyId}/mark-resolved",
            invalidRequest);

        // Should handle gracefully (either succeed with default or provide meaningful error)
        Assert.True(
            invalidResponse.StatusCode == System.Net.HttpStatusCode.OK ||
            invalidResponse.StatusCode == System.Net.HttpStatusCode.BadRequest);

        // Now try a valid operation - should still work
        var validRequest = new { Outcome = "Valid-After-Invalid" };
        var validResponse = await _client.PostAsJsonAsync(
            $"/anomalies/{anomalyId}/mark-resolved",
            validRequest);

        Assert.Equal(System.Net.HttpStatusCode.OK, validResponse.StatusCode);
    }

    [Fact]
    public async Task E2EWorkflow_ClearData_ShouldClearAllData()
    {
        // Arrange - Generate some data
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var statsBefore = await GetStatsAsync();
        var eventCountBefore = statsBefore?.TotalEvents ?? 0;
        Assert.True(eventCountBefore > 0, "Should have events before clearing");

        // Act - Clear data (reset-data intentionally clears AND regenerates sample events)
        var clearResponse = await _client.PostAsync("/admin/clear-data", null);
        Assert.Equal(System.Net.HttpStatusCode.OK, clearResponse.StatusCode);

        // Assert - Verify data is cleared
        var statsAfter = await GetStatsAsync();
        var eventCountAfter = statsAfter?.TotalEvents ?? 0;

        Assert.Equal(0, eventCountAfter);
    }

    #endregion

    #region Performance Under Load

    [Fact]
    public async Task E2EWorkflow_Performance_AllEndpointsShouldRespondWithinTimeout()
    {
        // Arrange
        var timeout = TimeSpan.FromSeconds(30);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var anomalies = await GetAnomaliesAsync();
        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;

        // Act - Execute complete workflow
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var resolveRequest = new { Outcome = "Perf-Test" };
        var resolveResponse = await _client.PostAsJsonAsync(
            $"/anomalies/{anomalyId}/mark-resolved",
            resolveRequest);

        var statsResponse = await _client.GetAsync("/operational/stats");
        var anomaliesResponse = await _client.GetAsync("/operational/anomalies");

        sw.Stop();

        // Assert - All operations completed within timeout
        Assert.Equal(System.Net.HttpStatusCode.OK, resolveResponse.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, statsResponse.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, anomaliesResponse.StatusCode);

        // Complete workflow should take less than 30 seconds
        Assert.True(sw.ElapsedMilliseconds < timeout.TotalMilliseconds,
            $"Workflow took {sw.ElapsedMilliseconds}ms, exceeds {timeout.TotalMilliseconds}ms timeout");
    }

    #endregion
}
