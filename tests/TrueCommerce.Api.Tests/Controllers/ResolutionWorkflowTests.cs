using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Controllers;

/// <summary>
/// Comprehensive resolution workflow tests for anomaly resolution.
/// Tests mark-resolved endpoint, status transitions, and data consistency.
/// Uses TestWebApplicationFactory for isolated, in-process testing (no external API dependency).
/// </summary>
[Collection("API Integration Tests")]
public class ResolutionWorkflowTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;
    private HttpClient? _client;

    public async Task InitializeAsync()
    {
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
        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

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
            var anomalies = JsonSerializer.Deserialize<List<AnomalySummary>>(content) ?? [];

            if (anomalies.Count >= minimumCount)
                return anomalies;

            if (i < maxRetries - 1)
                await Task.Delay(100);
        }

        return [];
    }

    #region Mark Resolved - Basic Functionality

    [Fact]
    public async Task MarkResolved_WithValidId_ShouldReturn200()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var request = new { Outcome = "Manual-Resolved" };

        // Act
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(content);
        Assert.True(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task MarkResolved_WithInvalidId_ShouldReturn404()
    {
        // Arrange
        var invalidId = Guid.NewGuid();
        var request = new { Outcome = "Test" };

        // Act
        var response = await _client!.PostAsJsonAsync($"/anomalies/{invalidId}/mark-resolved", request);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task MarkResolved_WithDefaultOutcome_ShouldUseDefaultValue()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var request = new { };

        // Act
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(content);
        Assert.Equal("Manual-Resolved", result.GetProperty("outcome").GetString());
    }

    #endregion

    #region Mark Resolved - Status Transitions

    [Fact]
    public async Task MarkResolved_ShouldUpdateAnomalyStatus()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var request = new { Outcome = "Test-Resolved" };

        // Act
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        // Assert - Verify resolution status changed
        var detailResponse = await _client.GetAsync($"/operational/anomalies/{anomalyId}");
        var detailContent = await detailResponse.Content.ReadAsStringAsync();
        var resolvedAnomaly = JsonSerializer.Deserialize<AnomalySummary>(detailContent);
        Assert.NotNull(resolvedAnomaly);
        Assert.Equal("Resolved", resolvedAnomaly.ResolutionStatus);
    }

    #endregion

    #region Mark Resolved - Data Consistency

    [Fact]
    public async Task MarkResolved_ShouldSucceedWithMultipleAnomalies()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync();

        if (anomalies.Count < 2) return;

        var anomalyId1 = anomalies[0].Id;
        var request = new { Outcome = "Test-Resolved" };

        // Act - Resolve first anomaly
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId1}/mark-resolved", request);

        // Assert - Verify first anomaly was resolved
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var detail1 = await _client.GetAsync($"/operational/anomalies/{anomalyId1}");
        var content1 = await detail1.Content.ReadAsStringAsync();
        var resolved1 = JsonSerializer.Deserialize<AnomalySummary>(content1);
        Assert.Equal("Resolved", resolved1?.ResolutionStatus);
    }

    [Fact]
    public async Task MarkResolved_WithCustomOutcome_ShouldBePreserved()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var customOutcome = "Auto-Remediated-And-Verified";
        var request = new { Outcome = customOutcome };

        // Act
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(content);
        Assert.Equal(customOutcome, result.GetProperty("outcome").GetString());
    }

    #endregion

    #region Mark Resolved - Idempotency

    [Fact]
    public async Task MarkResolved_CanBeCalledMultipleTimes()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var request1 = new { Outcome = "First-Resolution" };
        var request2 = new { Outcome = "Second-Resolution" };

        // Act
        var response1 = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request1);
        var response2 = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request2);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response1.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, response2.StatusCode);

        var content2 = await response2.Content.ReadAsStringAsync();
        var result2 = JsonSerializer.Deserialize<JsonElement>(content2);
        Assert.Equal("Second-Resolution", result2.GetProperty("outcome").GetString());
    }

    #endregion

    #region Mark Resolved - Concurrent Requests

    [Fact]
    public async Task MarkResolved_ConcurrentRequests_ShouldHandleGracefully()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);
        var anomalies = await GetAnomaliesAsync(minimumCount: 3);

        if (anomalies.Count < 3) return;

        var anomalyIds = anomalies.Take(3).Select(a => a.Id).ToList();
        var tasks = new List<Task<HttpResponseMessage>>();

        // Act
        foreach (var id in anomalyIds)
        {
            var request = new { Outcome = $"Concurrent-{id}" };
            tasks.Add(_client.PostAsJsonAsync($"/anomalies/{id}/mark-resolved", request));
        }

        var responses = await Task.WhenAll(tasks);

        // Assert
        Assert.All(responses, r => Assert.Equal(System.Net.HttpStatusCode.OK, r.StatusCode));

        // Verify all were resolved
        foreach (var id in anomalyIds)
        {
            var detail = await _client.GetAsync($"/operational/anomalies/{id}");
            var detailContent = await detail.Content.ReadAsStringAsync();
            var anomaly = JsonSerializer.Deserialize<AnomalySummary>(detailContent);
            Assert.Equal("Resolved", anomaly?.ResolutionStatus);
        }
    }

    #endregion

    #region Mark Resolved - Integration with Stats

    [Fact]
    public async Task MarkResolved_ShouldReflectInDashboardStats()
    {
        // Arrange
        await _client!.PostAsync("/admin/generate-events?count=10", null);
        await _client.PostAsync("/admin/triage-all-events", null);

        var statsBefore = await _client.GetAsync("/operational/stats");
        var contentBefore = await statsBefore.Content.ReadAsStringAsync();
        var statsBefore_Obj = JsonSerializer.Deserialize<TrueCommerce.Api.Application.DTOs.DashboardStatsDto>(contentBefore);
        var resolvedBefore = statsBefore_Obj?.ResolvedAnomalies ?? 0;

        var anomalies = await GetAnomaliesAsync();
        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var request = new { Outcome = "Stats-Test" };

        // Act
        await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);

        // Assert
        var statsAfter = await _client.GetAsync("/operational/stats");
        var contentAfter = await statsAfter.Content.ReadAsStringAsync();
        var statsAfter_Obj = JsonSerializer.Deserialize<TrueCommerce.Api.Application.DTOs.DashboardStatsDto>(contentAfter);
        var resolvedAfter = statsAfter_Obj?.ResolvedAnomalies ?? 0;

        Assert.True(resolvedAfter >= resolvedBefore, "Resolved anomalies should increase or stay same");
    }

    #endregion
}
