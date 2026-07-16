using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;
using FluentAssertions;
using TrueCommerce.Api;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Integration;

/// <summary>
/// Comprehensive endpoint integration tests covering all API routes
/// Tests HTTP routing, serialization, status codes, and response structures
/// </summary>
[Collection("API Integration Tests")]
public class EndpointIntegrationTests : IAsyncLifetime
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

    #region Partners Endpoints

    [Fact]
    public async Task GetPartners_ShouldReturn200_WithValidPartnerList()
    {
        var response = await _client!.GetAsync("/operational/partners");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        var partners = JsonSerializer.Deserialize<List<PartnerProfile>>(content);
        partners.Should().NotBeNull();
        partners.Should().NotBeEmpty();
        partners!.First().Id.Should().NotBe(Guid.Empty);
        partners.First().PartnerName.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetPartner_WithValidId_ShouldReturn200()
    {
        var partnersResponse = await _client!.GetAsync("/operational/partners");
        var partners = await partnersResponse.Content.ReadAsAsync<List<PartnerProfile>>();
        var partnerId = partners.First().Id;

        var response = await _client.GetAsync($"/operational/partners/{partnerId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var partnerContent = await response.Content.ReadAsStringAsync();
        var partner = JsonSerializer.Deserialize<PartnerProfile>(partnerContent);
        partner.Should().NotBeNull();
        partner.Id.Should().Be(partnerId);
        partner.PartnerName.Should().NotBeNullOrEmpty();
        partner.PartnerTier.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetPartner_WithInvalidId_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var response = await _client!.GetAsync($"/operational/partners/{invalidId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01")]
    [InlineData("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF")]
    public async Task GetPartner_WithSeededId_ShouldReturnCorrectPartner(string partnerId)
    {
        var response = await _client!.GetAsync($"/operational/partners/{partnerId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var partnerContent = await response.Content.ReadAsStringAsync();
        var partner = JsonSerializer.Deserialize<PartnerProfile>(partnerContent);
        partner.Should().NotBeNull();
        partner.Id.Should().Be(Guid.Parse(partnerId));
    }

    #endregion

    #region Events Endpoints

    [Fact]
    public async Task GetEvents_ShouldReturn200_WithValidEventList()
    {
        var response = await _client!.GetAsync("/operational/events");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var events = await response.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Should().NotBeNull();
    }

    [Fact]
    public async Task GetEvent_WithValidId_ShouldReturn200()
    {
        var eventsResponse = await _client!.GetAsync("/operational/events");
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();

        if (events.Count == 0) return;

        var eventId = events.First().Id;
        var response = await _client.GetAsync($"/operational/events/{eventId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var @event = JsonSerializer.Deserialize<OperationalEventRecord>(await response.Content.ReadAsStringAsync());
        @event.Should().NotBeNull();
        @event!.Id.Should().Be(eventId);
    }

    [Fact]
    public async Task GetEvent_WithInvalidId_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var response = await _client!.GetAsync($"/operational/events/{invalidId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetEvent_WithValidId_ShouldContainAllRequiredFields()
    {
        var eventsResponse = await _client!.GetAsync("/operational/events");
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();

        if (events.Count == 0) return;

        var eventId = events.First().Id;
        var response = await _client.GetAsync($"/operational/events/{eventId}");
        var @event = JsonSerializer.Deserialize<OperationalEventRecord>(await response.Content.ReadAsStringAsync());

        @event!.PartnerId.Should().NotBe(Guid.Empty);
        @event.CorrelationId.Should().NotBeNullOrEmpty();
        @event.SourceSystem.Should().NotBeNullOrEmpty();
        @event.SourceFormat.Should().NotBeNullOrEmpty();
        @event.EventType.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region Anomalies Endpoints

    [Fact]
    public async Task GetAnomalies_ShouldReturn200_WithValidAnomalyList()
    {
        var response = await _client!.GetAsync("/operational/anomalies");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var anomalies = await response.Content.ReadAsAsync<List<AnomalySummary>>();
        anomalies.Should().NotBeNull();
    }

    [Fact]
    public async Task GetAnomaly_WithValidId_ShouldReturn200()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var response = await _client.GetAsync($"/operational/anomalies/{anomalyId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var anomalyContent = await response.Content.ReadAsStringAsync();
        var anomaly = JsonSerializer.Deserialize<AnomalySummary>(anomalyContent);
        anomaly.Should().NotBeNull();
        anomaly.Id.Should().Be(anomalyId);
    }

    [Fact]
    public async Task GetAnomaly_WithInvalidId_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var response = await _client!.GetAsync($"/operational/anomalies/{invalidId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetAnomaly_ShouldContainSeverityAndStatus()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var response = await _client.GetAsync($"/operational/anomalies/{anomalyId}");
        var anomalyContent = await response.Content.ReadAsStringAsync();
        var anomaly = JsonSerializer.Deserialize<AnomalySummary>(anomalyContent);

        anomaly.Severity.Should().BeGreaterThanOrEqualTo(0);
        anomaly.Title.Should().NotBeNullOrEmpty();
        anomaly.PartnerId.Should().NotBe(Guid.Empty);
    }

    #endregion

    #region Triage History Endpoints

    [Fact]
    public async Task GetTriageHistory_ShouldReturn200()
    {
        var response = await _client!.GetAsync("/operational/triage-history");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Should().NotBeNull();
    }

    [Fact]
    public async Task GetTriageHistory_WithLimit_ShouldReturnLimitedResults()
    {
        var response = await _client!.GetAsync("/operational/triage-history?limit=10");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Count.Should().BeLessThanOrEqualTo(10);
    }

    [Fact]
    public async Task GetTriageHistory_WithNegativeLimit_ShouldReturn400()
    {
        var response = await _client!.GetAsync("/operational/triage-history?limit=-1");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetTriageHistory_WithPartnerId_ShouldFilterByPartner()
    {
        var partnerId = "6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01";
        var response = await _client!.GetAsync($"/operational/triage-history?partnerId={partnerId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();
        history.Should().NotBeNull();
    }

    [Fact]
    public async Task GetTriageById_WithValidId_ShouldReturn200()
    {
        var historyResponse = await _client!.GetAsync("/operational/triage-history?limit=1");
        var history = await historyResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();

        if (history.Count == 0) return;

        var triageId = history.First().Id;
        var response = await _client.GetAsync($"/operational/triage/{triageId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var triageContent = await response.Content.ReadAsStringAsync();
        var triage = JsonSerializer.Deserialize<TriageHistoryDto>(triageContent);
        triage.Should().NotBeNull();
        triage.Id.Should().Be(triageId);
    }

    [Fact]
    public async Task GetTriageById_WithInvalidId_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var response = await _client!.GetAsync($"/operational/triage/{invalidId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Resolution History Endpoints

    [Fact]
    public async Task GetResolutionHistory_ShouldReturn200()
    {
        var response = await _client!.GetAsync("/operational/resolution-history");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<ResolutionHistoryDto>>();
        history.Should().NotBeNull();
    }

    [Fact]
    public async Task GetResolutionHistory_WithLimit_ShouldReturnLimitedResults()
    {
        var response = await _client!.GetAsync("/operational/resolution-history?limit=10");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<ResolutionHistoryDto>>();
        history.Count.Should().BeLessThanOrEqualTo(10);
    }

    [Fact]
    public async Task GetResolutionHistory_WithAnomalyId_ShouldFilterByAnomaly()
    {
        var anomalyId = "93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102";
        var response = await _client!.GetAsync($"/operational/resolution-history?anomalyId={anomalyId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await response.Content.ReadAsAsync<List<ResolutionHistoryDto>>();
        history.Should().NotBeNull();
    }

    [Fact]
    public async Task GetResolutionById_WithValidId_ShouldReturn200()
    {
        var historyResponse = await _client!.GetAsync("/operational/resolution-history?limit=1");
        var history = await historyResponse.Content.ReadAsAsync<List<ResolutionHistoryDto>>();

        if (history.Count == 0) return;

        var resolutionId = history.First().Id;
        var response = await _client.GetAsync($"/operational/resolution/{resolutionId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resolutionContent = await response.Content.ReadAsStringAsync();
        var resolution = JsonSerializer.Deserialize<ResolutionHistoryDto>(resolutionContent);
        resolution.Should().NotBeNull();
        resolution.Id.Should().Be(resolutionId);
    }

    [Fact]
    public async Task GetResolutionById_WithInvalidId_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var response = await _client!.GetAsync($"/operational/resolution/{invalidId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Dashboard Stats Endpoint

    [Fact]
    public async Task GetDashboardStats_ShouldReturn200()
    {
        var response = await _client!.GetAsync("/operational/stats");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var statsContent = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);
        stats.Should().NotBeNull();
    }

    [Fact]
    public async Task GetDashboardStats_ShouldContainValidMetrics()
    {
        var response = await _client!.GetAsync("/operational/stats");
        var statsContent = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);

        stats.TotalEvents.Should().BeGreaterThanOrEqualTo(0);
        stats.PendingEvents.Should().BeGreaterThanOrEqualTo(0);
        stats.TriagedEvents.Should().BeGreaterThanOrEqualTo(0);
        stats.TotalAnomalies.Should().BeGreaterThanOrEqualTo(0);
        stats.SuccessRatePercent.Should().BeGreaterThanOrEqualTo(0);
        stats.LastRefreshUtc.Should().NotBe(default(DateTimeOffset));
    }

    [Fact]
    public async Task GetDashboardStats_ShouldContainPartnerBreakdown()
    {
        var response = await _client!.GetAsync("/operational/stats");
        var statsContent = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);

        stats.PartnerBreakdown.Should().NotBeNull();
        foreach (var partner in stats.PartnerBreakdown)
        {
            partner.PartnerId.Should().NotBe(Guid.Empty);
            partner.PartnerName.Should().NotBeNullOrEmpty();
            partner.EventsGenerated.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    #endregion

    #region Mark Resolved Endpoint

    [Fact]
    public async Task MarkAnomalyResolved_WithValidAnomaly_ShouldReturn200()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var request = new { outcome = "Manual-Resolved" };
        var response = await _client.PostAsJsonAsync($"/anomalies/{anomalyId}/mark-resolved", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        result.GetProperty("success").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task MarkAnomalyResolved_WithInvalidAnomaly_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var request = new { outcome = "Manual-Resolved" };
        var response = await _client!.PostAsJsonAsync($"/anomalies/{invalidId}/mark-resolved", request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Agent Actions Endpoint

    [Fact]
    public async Task GetAgentActions_WithValidAnomaly_ShouldReturn200()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var response = await _client.GetAsync($"/operational/anomalies/{anomalyId}/agent-actions");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var actions = await response.Content.ReadAsAsync<List<AgentActionDto>>();
        actions.Should().NotBeNull();
    }

    [Fact]
    public async Task GetAgentActions_WithInvalidAnomaly_ShouldReturn404()
    {
        var invalidId = Guid.NewGuid();
        var response = await _client!.GetAsync($"/operational/anomalies/{invalidId}/agent-actions");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Admin Endpoints

    [Fact]
    public async Task ClearData_ShouldReturn200()
    {
        var response = await _client!.PostAsync("/admin/clear-data", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GenerateEvents_ShouldReturn200()
    {
        await _client!.PostAsync("/admin/clear-data", null);

        var response = await _client.PostAsync("/admin/generate-events?count=10", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        result.GetProperty("EventsGenerated").GetInt32().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task ResetData_ShouldReturn200()
    {
        var response = await _client!.PostAsync("/admin/reset-data", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        result.GetProperty("EventsGenerated").GetInt32().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task TriageAllEvents_ShouldReturn200()
    {
        var response = await _client!.PostAsync("/admin/triage-all-events", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        result.GetProperty("EventsTriaged").GetInt32().Should().BeGreaterThanOrEqualTo(0);
    }

    #endregion

    #region Response Structure Validation

    [Fact]
    public async Task PartnerProfile_ShouldHaveAllRequiredFields()
    {
        var response = await _client!.GetAsync("/operational/partners?limit=1");
        var partners = await response.Content.ReadAsAsync<List<PartnerProfile>>();

        if (partners.Count == 0) return;

        var partner = partners.First();
        partner.Id.Should().NotBe(Guid.Empty);
        partner.PartnerCode.Should().NotBeNullOrEmpty();
        partner.PartnerName.Should().NotBeNullOrEmpty();
        partner.PartnerTier.Should().NotBeNullOrEmpty();
        partner.SourceSystem.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task TriageHistoryDto_ShouldHaveAllRequiredFields()
    {
        var response = await _client!.GetAsync("/operational/triage-history?limit=1");
        var history = await response.Content.ReadAsAsync<List<TriageHistoryDto>>();

        if (history.Count == 0) return;

        var triage = history.First();
        triage.Id.Should().NotBe(Guid.Empty);
        triage.PartnerId.Should().NotBe(Guid.Empty);
        triage.ErrorCategory.Should().NotBeNullOrEmpty();
        triage.Severity.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task ResolutionHistoryDto_ShouldHaveAllRequiredFields()
    {
        var response = await _client!.GetAsync("/operational/resolution-history?limit=1");
        var history = await response.Content.ReadAsAsync<List<ResolutionHistoryDto>>();

        if (history.Count == 0) return;

        var resolution = history.First();
        resolution.Id.Should().NotBe(Guid.Empty);
        resolution.AnomalyId.Should().NotBe(Guid.Empty);
        resolution.PartnerId.Should().NotBe(Guid.Empty);
        resolution.ResolutionState.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region Content Type Validation

    [Fact]
    public async Task GetPartners_ShouldReturnJsonContentType()
    {
        var response = await _client!.GetAsync("/operational/partners");
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task GetAnomalies_ShouldReturnJsonContentType()
    {
        var response = await _client!.GetAsync("/operational/anomalies");
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task GetEvents_ShouldReturnJsonContentType()
    {
        var response = await _client!.GetAsync("/operational/events");
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
    }

    #endregion
}



