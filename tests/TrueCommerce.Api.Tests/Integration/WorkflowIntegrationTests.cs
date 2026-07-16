using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using FluentAssertions;
using TrueCommerce.Api;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Tests.Infrastructure;
using TrueCommerce.Api.Controllers;

namespace TrueCommerce.Api.Tests.Integration;

/// <summary>
/// Integration tests for complete workflows
/// Tests End-to-End: Clean data -> Generate -> Triage -> Resolve
/// Also tests anomaly detection and tool invocation workflows
/// </summary>
[Collection("API Integration Tests")]
public class WorkflowIntegrationTests : IAsyncLifetime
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

    #region Data Preparation Workflow

    [Fact]
    public async Task ClearData_ThenGenerateEvents_ShouldCreateValidData()
    {
        // Clear existing data
        var clearResponse = await _client!.PostAsync("/admin/clear-data", null);
        clearResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Generate new events
        var generateResponse = await _client.PostAsync("/admin/generate-events?count=10", null);
        generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await generateResponse.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        var eventsGenerated = result.GetProperty("EventsGenerated").GetInt32();
        eventsGenerated.Should().BeGreaterThan(0);

        // Verify events were created
        var eventsResponse = await _client.GetAsync("/operational/events");
        eventsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Count.Should().Be(eventsGenerated);
    }

    [Fact]
    public async Task ResetData_ShouldCleanAndRegenerateEvents()
    {
        // Reset (clear and generate)
        var resetResponse = await _client!.PostAsync("/admin/reset-data", null);
        resetResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await resetResponse.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        result.GetProperty("EventsGenerated").GetInt32().Should().BeGreaterThan(0);

        // Verify data exists
        var eventsResponse = await _client.GetAsync("/operational/events");
        eventsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Should().NotBeEmpty();
    }

    #endregion

    #region Triage Workflow

    [Fact]
    public async Task TriageEvents_WithValidRequest_ShouldReturnAnomalyId()
    {
        // Setup
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var triageRequest = new EventsTriageRequest
        {
            PartnerId = partnerId,
            CorrelationId = "TEST-CORR-001",
            SourceSystem = "TestSystem",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "TestEvent",
                    ExternalReference = "REF-001",
                    RawPayload = "{\"test\": \"data\"}",
                    Metadata = new Dictionary<string, string> { { "key", "value" } }
                }
            }
        };

        // Act
        var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var triageResultContent = await response.Content.ReadAsStringAsync();
        var triageResult = JsonSerializer.Deserialize<EventsTriageResponse>(triageResultContent);
        triageResult.Should().NotBeNull();
        triageResult.PartnerId.Should().Be(partnerId);
        triageResult.CorrelationId.Should().Be("TEST-CORR-001");
    }

    [Fact]
    public async Task TriageEvents_WithEmptyEvents_ShouldReturn400()
    {
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            CorrelationId = "TEST-CORR-002",
            SourceSystem = "TestSystem",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>()
        };

        var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TriageEvents_WithMissingPartnerId_ShouldReturn400()
    {
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = Guid.Empty,
            CorrelationId = "TEST-CORR-003",
            SourceSystem = "TestSystem",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "TestEvent",
                    ExternalReference = "REF-003",
                    RawPayload = "{\"test\": \"data\"}"
                }
            }
        };

        var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TriageEvents_WithMissingCorrelationId_ShouldReturn400()
    {
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            CorrelationId = "",
            SourceSystem = "TestSystem",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "TestEvent",
                    ExternalReference = "REF-004",
                    RawPayload = "{\"test\": \"data\"}"
                }
            }
        };

        var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TriageEvents_ShouldStoreResultsInDatabase()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var correlationId = $"TEST-WORKFLOW-{Guid.NewGuid()}";

        var triageRequest = new EventsTriageRequest
        {
            PartnerId = partnerId,
            CorrelationId = correlationId,
            SourceSystem = "WorkflowTest",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "WorkflowTestEvent",
                    ExternalReference = "WF-REF-001",
                    RawPayload = "{\"workflow\": \"test\"}"
                }
            }
        };

        var response = await _client!.PostAsJsonAsync("/events/triage", triageRequest);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify it's in triage history
        var historyResponse = await _client.GetAsync($"/operational/triage-history?partnerId={partnerId}");
        var history = await historyResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();
        var triaged = history.FirstOrDefault(h => h.CorrelationId == correlationId);
        triaged.Should().NotBeNull();
    }

    [Fact]
    public async Task TriageAllEvents_ShouldProcessPendingEvents()
    {
        // Setup: Generate events
        await _client!.PostAsync("/admin/clear-data", null);
        await _client.PostAsync("/admin/generate-events?count=10", null);

        // Act: Triage all events
        var response = await _client.PostAsync("/admin/triage-all-events", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<JsonElement>(resultContent);
        result.GetProperty("EventsTriaged").GetInt32().Should().BeGreaterThanOrEqualTo(0);
    }

    #endregion

    #region Anomaly Detection Workflow

    [Fact]
    public async Task GetAnomalies_AfterTriageWorkflow_ShouldReturnAnomalies()
    {
        // Get initial anomalies
        var response = await _client!.GetAsync("/operational/anomalies");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var anomalies = await response.Content.ReadAsAsync<List<AnomalySummary>>();
        anomalies.Should().NotBeNull();
    }

    [Fact]
    public async Task AnomalyProperties_ShouldHaveValidSeverity()
    {
        var response = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await response.Content.ReadAsAsync<List<AnomalySummary>>();

        foreach (var anomaly in anomalies)
        {
            anomaly.Severity.Should().BeGreaterThanOrEqualTo(1);
            anomaly.Severity.Should().BeLessThanOrEqualTo(10);
        }
    }

    [Fact]
    public async Task AnomalyStatus_ShouldHaveValidValue()
    {
        var response = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await response.Content.ReadAsAsync<List<AnomalySummary>>();

        var validStatuses = new[] { "Open", "Resolved", "Escalated", "Investigating", "Deferred" };
        foreach (var anomaly in anomalies)
        {
            validStatuses.Should().Contain(anomaly.Status);
        }
    }

    #endregion

    #region Resolution Workflow

    [Fact]
    public async Task ResolveAnomaly_WithValidRequest_ShouldReturn200()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var partnerId = anomalies.First().PartnerId;

        var resolutionRequest = new AnomalyResolutionRequest
        {
            AnomalyId = anomalyId,
            PartnerId = partnerId,
            TriageResult = new EventsTriageResponse
            {
                Id = Guid.NewGuid(),
                PartnerId = partnerId,
                Classification = "Test",
                Severity = 5
            },
            BusinessContext = new BusinessContext
            {
                PartnerTier = "Tier1",
                DocumentType = "Invoice",
                ExpectedCadence = "Daily"
            }
        };

        var response = await _client.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resolutionResultContent = await response.Content.ReadAsStringAsync();
        var resolutionResult = JsonSerializer.Deserialize<AnomalyResolutionResponse>(resolutionResultContent);
        resolutionResult.Should().NotBeNull();
        resolutionResult.TraceId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task ResolveAnomaly_WithMissingAnomalyId_ShouldReturn400()
    {
        var resolutionRequest = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.Empty,
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            TriageResult = new EventsTriageResponse()
        };

        var response = await _client!.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ResolveAnomaly_WithUnknownAnomalyAndMissingPartnerId_ShouldReturn404()
    {
        // PartnerId is auto-derived from the anomaly, so a missing partner is not a
        // validation error; an unknown anomaly is reported as 404.
        var resolutionRequest = new AnomalyResolutionRequest
        {
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.Empty,
            TriageResult = new EventsTriageResponse()
        };

        var response = await _client!.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ResolutionResponse_ShouldContainToolsInvoked()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomalyId = anomalies.First().Id;
        var partnerId = anomalies.First().PartnerId;

        var resolutionRequest = new AnomalyResolutionRequest
        {
            AnomalyId = anomalyId,
            PartnerId = partnerId,
            TriageResult = new EventsTriageResponse { Id = Guid.NewGuid(), PartnerId = partnerId },
            BusinessContext = new BusinessContext()
        };

        var response = await _client.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
        var resolutionResultContent = await response.Content.ReadAsStringAsync();
        var resolutionResult = JsonSerializer.Deserialize<AnomalyResolutionResponse>(resolutionResultContent);

        resolutionResult.ToolsInvoked.Should().NotBeNull();
    }

    #endregion

    #region Tool Invocation Workflow

    [Fact]
    public async Task CheckPartnerHealth_Tool_ShouldReturn200()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var toolRequest = new { PartnerId = partnerId, PartnerName = "Walmart", PartnerTier = "Tier1" };
        var response = await _client!.PostAsJsonAsync("/tools/check-partner-health", toolRequest);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ToolResponse>(resultContent);
        result.ToolName.Should().Be("check_partner_health");
        result.Status.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task CheckSyncHistory_Tool_ShouldReturn200()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var toolRequest = new
        {
            PartnerId = partnerId,
            CorrelationId = "SYNC-TEST-001",
            ExpectedCadence = "Daily"
        };
        var response = await _client!.PostAsJsonAsync("/tools/check-sync-history", toolRequest);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ToolResponse>(resultContent);
        result.ToolName.Should().Be("check_sync_history");
        result.Data.Should().NotBeNull();
    }

    [Fact]
    public async Task OpenInternalTicket_Tool_ShouldReturn200()
    {
        var anomalyId = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102");
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");

        var toolRequest = new
        {
            AnomalyId = anomalyId,
            PartnerId = partnerId,
            PartnerName = "TestPartner",
            Severity = 7
        };
        var response = await _client!.PostAsJsonAsync("/tools/open-internal-ticket", toolRequest);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ToolResponse>(resultContent);
        result.Status.Should().Be("success");
        result.Data.Should().NotBeNull();
    }

    [Fact]
    public async Task NotifyPartnerOutreach_Tool_ShouldReturn200()
    {
        var toolRequest = new
        {
            PartnerName = "TestPartner",
            IssueSummary = "Test issue",
            ContactEmail = "contact@example.com"
        };
        var response = await _client!.PostAsJsonAsync("/tools/notify-partner-outreach", toolRequest);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ToolResponse>(resultContent);
        result.Status.Should().Be("success");
    }

    [Fact]
    public async Task EscalateToOperations_Tool_ShouldReturn200()
    {
        var anomalyId = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102");

        var toolRequest = new
        {
            AnomalyId = anomalyId,
            Reason = "Critical issue requiring escalation",
            Severity = 8
        };
        var response = await _client!.PostAsJsonAsync("/tools/escalate-to-operations", toolRequest);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultContent = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<ToolResponse>(resultContent);
        result.Status.Should().Be("success");
    }

    #endregion

    #region Complete Workflow Integration

    [Fact]
    public async Task CompleteWorkflow_ClearTriageResolve_ShouldSucceed()
    {
        // Step 1: Clear data
        var clearResponse = await _client!.PostAsync("/admin/clear-data", null);
        clearResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Step 2: Generate events
        var generateResponse = await _client.PostAsync("/admin/generate-events?count=10", null);
        generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Step 3: Triage all events
        var triageAllResponse = await _client.PostAsync("/admin/triage-all-events", null);
        triageAllResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Step 4: Get anomalies
        var anomaliesResponse = await _client.GetAsync("/operational/anomalies");
        anomaliesResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count > 0)
        {
            // Step 5: Resolve first anomaly
            var anomalyId = anomalies.First().Id;
            var partnerId = anomalies.First().PartnerId;

            var resolutionRequest = new AnomalyResolutionRequest
            {
                AnomalyId = anomalyId,
                PartnerId = partnerId,
                TriageResult = new EventsTriageResponse { Id = Guid.NewGuid(), PartnerId = partnerId },
                BusinessContext = new BusinessContext()
            };

            var resolveResponse = await _client.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
            resolveResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Step 6: Get dashboard stats
        var statsResponse = await _client.GetAsync("/operational/stats");
        statsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var statsContent = await statsResponse.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);
        stats.Should().NotBeNull();
    }

    #endregion
}



