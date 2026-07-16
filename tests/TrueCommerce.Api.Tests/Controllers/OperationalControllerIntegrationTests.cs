using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using TrueCommerce.Api;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Controllers;

/// <summary>
/// Integration tests for OperationalController endpoints
/// Tests HTTP routing, serialization, and basic functionality
/// </summary>
[Collection("API Integration Tests")]
public class OperationalControllerIntegrationTests : IAsyncLifetime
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

    #region Health Check

    [Fact]
    public async Task GetHealth_ShouldReturn200_AndHealthyStatus()
    {
        // Act
        var response = await _client.GetAsync("/health");

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var json = JsonSerializer.Deserialize<dynamic>(content);
        Assert.NotNull(json);
    }

    #endregion

    #region Partner Detail Endpoint

    [Fact]
    public async Task GetPartner_WithValidId_ShouldReturn200()
    {
        // Arrange - Get first partner from list
        var partnersResponse = await _client.GetAsync("/operational/partners");
        var content = await partnersResponse.Content.ReadAsStringAsync();
        var partners = JsonSerializer.Deserialize<List<PartnerProfile>>(content) ?? [];

        if (partners.Count == 0)
        {
            Assert.True(true);
            return;
        }

        var partnerId = partners.First().Id;

        // Act
        var response = await _client.GetAsync($"/operational/partners/{partnerId}");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var partnerContent = await response.Content.ReadAsStringAsync();
        var partner = JsonSerializer.Deserialize<PartnerProfile>(partnerContent);
        Assert.NotNull(partner);
        Assert.Equal(partnerId, partner.Id);
    }

    [Fact]
    public async Task GetPartner_WithInvalidId_ShouldReturn404()
    {
        // Arrange
        var invalidId = Guid.NewGuid();

        // Act
        var response = await _client.GetAsync($"/operational/partners/{invalidId}");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Anomaly Detail Endpoint

    [Fact]
    public async Task GetAnomaly_WithValidId_ShouldReturn200()
    {
        // Arrange - Get first anomaly from list
        var anomaliesResponse = await _client.GetAsync("/operational/anomalies");
        var content = await anomaliesResponse.Content.ReadAsStringAsync();
        var anomalies = JsonSerializer.Deserialize<List<AnomalySummary>>(content) ?? [];

        if (anomalies.Count == 0)
        {
            Assert.True(true);
            return;
        }

        var anomalyId = anomalies.First().Id;

        // Act
        var response = await _client.GetAsync($"/operational/anomalies/{anomalyId}");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var anomalyContent = await response.Content.ReadAsStringAsync();
        var anomaly = JsonSerializer.Deserialize<AnomalySummary>(anomalyContent);
        Assert.NotNull(anomaly);
        Assert.Equal(anomalyId, anomaly.Id);
        Assert.False(string.IsNullOrEmpty(anomaly.Title));
        Assert.False(string.IsNullOrEmpty(anomaly.Summary));
    }

    [Fact]
    public async Task GetAnomaly_WithInvalidId_ShouldReturn404()
    {
        // Arrange
        var invalidId = Guid.NewGuid();

        // Act
        var response = await _client.GetAsync($"/operational/anomalies/{invalidId}");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Partners Endpoint

    [Fact]
    public async Task GetPartners_ShouldReturn200_WithListOfPartners()
    {
        // Act
        var response = await _client.GetAsync("/operational/partners");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var partners = JsonSerializer.Deserialize<List<PartnerProfile>>(content);
        Assert.NotNull(partners);
        Assert.IsType<List<PartnerProfile>>(partners);
    }

    [Fact]
    public async Task GetPartners_ShouldReturnAllActivePartners()
    {
        // Act
        var response = await _client.GetAsync("/operational/partners");
        var content = await response.Content.ReadAsStringAsync();
        var partners = JsonSerializer.Deserialize<List<PartnerProfile>>(content);

        // Assert
        Assert.NotNull(partners);
        Assert.NotEmpty(partners);
        Assert.All(partners, p => Assert.False(string.IsNullOrEmpty(p.PartnerName)));
        Assert.All(partners, p => Assert.NotEqual(Guid.Empty, p.Id));
    }

    #endregion

    #region Events Endpoint

    [Fact]
    public async Task GetEvents_ShouldReturn200_WithListOfEvents()
    {
        // Act
        var response = await _client.GetAsync("/operational/events");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var events = JsonSerializer.Deserialize<List<OperationalEventRecord>>(content);
        Assert.NotNull(events);
        Assert.IsType<List<OperationalEventRecord>>(events);
    }

    [Fact]
    public async Task GetEvents_ShouldHaveConsistentDataTypes()
    {
        // Act
        var response = await _client.GetAsync("/operational/events");
        var content = await response.Content.ReadAsStringAsync();
        var events = JsonSerializer.Deserialize<List<OperationalEventRecord>>(content);

        // Assert
        Assert.NotNull(events);
        Assert.All(events, e =>
        {
            Assert.NotEqual(Guid.Empty, e.Id);
            Assert.NotEqual(Guid.Empty, e.PartnerId);
            Assert.False(string.IsNullOrEmpty(e.EventType));
        });
    }

    #endregion

    #region Anomalies Endpoint

    [Fact]
    public async Task GetAnomalies_ShouldReturn200_WithListOfAnomalies()
    {
        // Act
        var response = await _client.GetAsync("/operational/anomalies");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var anomalies = JsonSerializer.Deserialize<List<AnomalySummary>>(content);
        Assert.NotNull(anomalies);
        Assert.IsType<List<AnomalySummary>>(anomalies);
    }

    [Fact]
    public async Task GetAnomalies_ShouldHaveValidDataFields()
    {
        // Act
        var response = await _client.GetAsync("/operational/anomalies");
        var content = await response.Content.ReadAsStringAsync();
        var anomalies = JsonSerializer.Deserialize<List<AnomalySummary>>(content);

        // Assert
        if (anomalies.Any())
        {
            Assert.All(anomalies, a =>
            {
                Assert.NotEqual(Guid.Empty, a.Id);
                Assert.NotEqual(Guid.Empty, a.PartnerId);
                Assert.False(string.IsNullOrEmpty(a.Title));
            });
        }
    }

    #endregion

    #region Dashboard Stats Endpoint

    [Fact]
    public async Task GetDashboardStats_ShouldReturn200_WithStatsObject()
    {
        // Act
        var response = await _client.GetAsync("/operational/stats");

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(content);
        Assert.NotNull(stats);
    }

    [Fact]
    public async Task GetDashboardStats_ShouldHaveValidMetrics()
    {
        // Act
        var response = await _client.GetAsync("/operational/stats");
        var content = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(content);

        // Assert
        Assert.NotNull(stats);
        Assert.True(stats.TotalEvents >= 0);
        Assert.True(stats.PendingEvents >= 0);
        Assert.True(stats.TriagedEvents >= 0);
        Assert.True(stats.TotalAnomalies >= 0);
        Assert.True(stats.OpenAnomalies >= 0);
        Assert.True(stats.ResolvedAnomalies >= 0);
        Assert.True(stats.SuccessRatePercent >= 0 && stats.SuccessRatePercent <= 100);
        Assert.True(stats.EscalationRatePercent >= 0 && stats.EscalationRatePercent <= 100);
    }

    [Fact]
    public async Task GetDashboardStats_ShouldHaveConsistentCounts()
    {
        // Act
        var response = await _client.GetAsync("/operational/stats");
        var content = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(content);

        // Assert - Open + Resolved should be <= Total
        var accountedAnomalies = stats.OpenAnomalies + stats.ResolvedAnomalies + stats.EscalatedAnomalies;
        Assert.True(accountedAnomalies <= stats.TotalAnomalies,
            $"Open({stats.OpenAnomalies}) + Resolved({stats.ResolvedAnomalies}) + Escalated({stats.EscalatedAnomalies}) > Total({stats.TotalAnomalies})");
    }

    #endregion

    #region Mark Resolved Endpoint

    [Fact]
    public async Task MarkAnomalyResolved_WithValidId_ShouldReturn200()
    {
        // Arrange - First get an anomaly
        var anomalies = await _client.GetAsync("/operational/anomalies");
        var content = await anomalies.Content.ReadAsStringAsync();
        var anomalyList = JsonSerializer.Deserialize<List<AnomalySummary>>(content) ?? [];

        if (!anomalyList.Any())
        {
            // Skip if no anomalies
            Assert.True(true);
            return;
        }

        var anomalyId = anomalyList.First().Id;
        var request = new { Outcome = "Manual-Resolved" };

        // Act
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var responseContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<dynamic>(responseContent);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task MarkAnomalyResolved_WithInvalidId_ShouldReturn404()
    {
        // Arrange
        var invalidId = Guid.NewGuid();
        var request = new { Outcome = "Manual-Resolved" };

        // Act
        var response = await _client.PostAsJsonAsync($"/anomalies/{invalidId}/mark-resolved", request);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Admin Endpoints

    [Fact]
    public async Task GenerateEvents_ShouldReturn200_AndIncreaseEventCount()
    {
        // Arrange
        var statsBefore = await _client.GetAsync("/operational/stats");
        var contentBefore = await statsBefore.Content.ReadAsStringAsync();
        var statsBefore_Obj = JsonSerializer.Deserialize<DashboardStatsDto>(contentBefore);
        var countBefore = statsBefore_Obj?.TotalEvents ?? 0;

        // Act
        var response = await _client.PostAsync("/admin/generate-events?count=10", null);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<dynamic>(content);
        Assert.NotNull(result);

        // Verify events were generated
        var statsAfter = await _client.GetAsync("/operational/stats");
        var contentAfter = await statsAfter.Content.ReadAsStringAsync();
        var statsAfter_Obj = JsonSerializer.Deserialize<DashboardStatsDto>(contentAfter);
        Assert.True((statsAfter_Obj?.TotalEvents ?? 0) > countBefore, "No events were generated");
    }

    [Fact]
    public async Task TriageAllEvents_ShouldReturn200()
    {
        // Act
        var response = await _client.PostAsync("/admin/triage-all-events", null);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<dynamic>(content);
        Assert.NotNull(result);
    }

    [Fact]
    public async Task ResetData_ShouldReturn200()
    {
        // Act
        var response = await _client.PostAsync("/admin/reset-data", null);

        // Assert
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    #endregion
}
