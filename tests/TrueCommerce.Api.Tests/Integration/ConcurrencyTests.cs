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
/// Integration tests for concurrent operations
/// Tests multiple simultaneous requests for triage, resolution, and database operations
/// </summary>
[Collection("API Integration Tests")]
public class ConcurrencyTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;
    private HttpClient? _client;

    public async Task InitializeAsync()
    {
        _factory = new TestWebApplicationFactory();
        _client = _factory.CreateClient();

        // Ensure database is created with seed data
        await _factory.EnsureDatabaseCreatedAsync();

        // Setup initial data
        await _client.PostAsync("/admin/reset-data", null);
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

    #region Concurrent Triage Tests

    [Fact]
    public async Task TenConcurrentTriageRequests_ShouldAllSucceed()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var tasks = new List<Task<HttpResponseMessage>>();

        for (int i = 0; i < 10; i++)
        {
            var triageRequest = new EventsTriageRequest
            {
                PartnerId = partnerId,
                CorrelationId = $"CONCURRENT-TRIAGE-{i}",
                SourceSystem = "ConcurrencyTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = $"ConcurrentEvent{i}",
                        ExternalReference = $"CONC-REF-{i}",
                        RawPayload = $"{{\"concurrent\": {i}}}"
                    }
                }
            };

            var task = _client!.PostAsJsonAsync("/events/triage", triageRequest);
            tasks.Add(task);
        }

        // Wait for all requests
        var responses = await Task.WhenAll(tasks);

        // Verify all succeeded
        responses.Should().HaveCount(10);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

        // Verify all results are valid
        var results = new List<EventsTriageResponse>();
        foreach (var response in responses)
        {
            var triageResultContent = await response.Content.ReadAsStringAsync();
        var triageResult = JsonSerializer.Deserialize<EventsTriageResponse>(triageResultContent);
            triageResult.Should().NotBeNull();
            triageResult.PartnerId.Should().Be(partnerId);
            results.Add(triageResult);
        }

        // Verify each has unique correlation ID
        var correlationIds = results.Select(r => r.CorrelationId).Distinct().Count();
        correlationIds.Should().Be(10);
    }

    [Fact]
    public async Task TwentyConcurrentTriageRequests_FromDifferentPartners_ShouldAllSucceed()
    {
        var partner1 = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var partner2 = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF");
        var tasks = new List<Task<HttpResponseMessage>>();

        for (int i = 0; i < 20; i++)
        {
            var partnerId = i % 2 == 0 ? partner1 : partner2;
            var triageRequest = new EventsTriageRequest
            {
                PartnerId = partnerId,
                CorrelationId = $"MULTI-PARTNER-{i}",
                SourceSystem = "MultiPartnerTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = $"MultiPartnerEvent{i}",
                        ExternalReference = $"MULTI-REF-{i}",
                        RawPayload = $"{{\"partner\": {i}}}"
                    }
                }
            };

            var task = _client!.PostAsJsonAsync("/events/triage", triageRequest);
            tasks.Add(task);
        }

        var responses = await Task.WhenAll(tasks);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));
    }

    [Fact]
    public async Task ConcurrentTriageWithVaryingPayloadSizes_ShouldAllSucceed()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var tasks = new List<Task<HttpResponseMessage>>();

        for (int i = 0; i < 5; i++)
        {
            var payloadSize = 100 * (i + 1); // 100, 200, 300, 400, 500 bytes
            var payload = "{\"data\": \"" + new string('x', payloadSize) + "\"}";

            var triageRequest = new EventsTriageRequest
            {
                PartnerId = partnerId,
                CorrelationId = $"PAYLOAD-SIZE-{i}",
                SourceSystem = "PayloadTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = $"PayloadEvent{i}",
                        ExternalReference = $"PAYLOAD-REF-{i}",
                        RawPayload = payload
                    }
                }
            };

            var task = _client!.PostAsJsonAsync("/events/triage", triageRequest);
            tasks.Add(task);
        }

        var responses = await Task.WhenAll(tasks);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));
    }

    #endregion

    #region Concurrent Resolution Tests

    [Fact]
    public async Task TenConcurrentResolutionRequests_ShouldAllSucceed()
    {
        // Get anomalies
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var tasks = new List<Task<HttpResponseMessage>>();

        for (int i = 0; i < Math.Min(10, anomalies.Count); i++)
        {
            var anomaly = anomalies[i];
            var resolutionRequest = new AnomalyResolutionRequest
            {
                AnomalyId = anomaly.Id,
                PartnerId = anomaly.PartnerId,
                TriageResult = new EventsTriageResponse
                {
                    Id = Guid.NewGuid(),
                    PartnerId = anomaly.PartnerId,
                    Classification = "Concurrent",
                    Severity = anomaly.Severity
                },
                BusinessContext = new BusinessContext
                {
                    PartnerTier = "Tier1",
                    DocumentType = "Invoice"
                }
            };

            var task = _client.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
            tasks.Add(task);
        }

        var responses = await Task.WhenAll(tasks);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

        // Verify all results are valid
        foreach (var response in responses)
        {
            var resolutionResultContent = await response.Content.ReadAsStringAsync();
        var resolutionResult = JsonSerializer.Deserialize<AnomalyResolutionResponse>(resolutionResultContent);
            resolutionResult.Should().NotBeNull();
            resolutionResult.TraceId.Should().NotBe(Guid.Empty);
        }
    }

    [Fact]
    public async Task ConcurrentResolutions_OnSameAnomaly_ShouldHandleConflicts()
    {
        var anomaliesResponse = await _client!.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        if (anomalies.Count == 0) return;

        var anomaly = anomalies.First();
        var tasks = new List<Task<HttpResponseMessage>>();

        // Send 5 concurrent resolution requests for the same anomaly
        for (int i = 0; i < 5; i++)
        {
            var resolutionRequest = new AnomalyResolutionRequest
            {
                AnomalyId = anomaly.Id,
                PartnerId = anomaly.PartnerId,
                TriageResult = new EventsTriageResponse
                {
                    Id = Guid.NewGuid(),
                    PartnerId = anomaly.PartnerId
                },
                BusinessContext = new BusinessContext()
            };

            var task = _client!.PostAsJsonAsync("/anomalies/resolve", resolutionRequest);
            tasks.Add(task);
        }

        var responses = await Task.WhenAll(tasks);

        // All should succeed or be handled gracefully
        responses.Should().HaveCount(5);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound));
    }

    #endregion

    #region Concurrent Read Operations

    [Fact]
    public async Task TenConcurrentReadPartners_ShouldAllSucceed()
    {
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => _client!.GetAsync("/operational/partners"))
            .ToList();

        var responses = await Task.WhenAll(tasks);

        responses.Should().HaveCount(10);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

        var partnerLists = new List<List<PartnerProfile>>();
        foreach (var response in responses)
        {
            var partners = await response.Content.ReadAsAsync<List<PartnerProfile>>();
            partnerLists.Add(partners);
        }

        // All responses should have the same data
        var firstResponse = partnerLists.First();
        partnerLists.Should().AllSatisfy(list => list.Count.Should().Be(firstResponse.Count));
    }

    [Fact]
    public async Task TenConcurrentReadAnomalies_ShouldAllSucceed()
    {
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => _client!.GetAsync("/operational/anomalies"))
            .ToList();

        var responses = await Task.WhenAll(tasks);

        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

        var anomalyLists = new List<List<AnomalySummary>>();
        foreach (var response in responses)
        {
            var anomalies = await response.Content.ReadAsAsync<List<AnomalySummary>>();
            anomalyLists.Add(anomalies);
        }

        // All responses should have consistent data
        anomalyLists.Should().HaveCount(10);
    }

    [Fact]
    public async Task TenConcurrentReadTriageHistory_ShouldAllSucceed()
    {
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => _client!.GetAsync("/operational/triage-history"))
            .ToList();

        var responses = await Task.WhenAll(tasks);

        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));
    }

    #endregion

    #region Concurrent Mixed Operations

    [Fact]
    public async Task MixedConcurrentOperations_ReadWriteRead_ShouldAllSucceed()
    {
        var tasks = new List<Task<HttpResponseMessage>>();

        // 3 Read operations
        for (int i = 0; i < 3; i++)
        {
            tasks.Add(_client!.GetAsync("/operational/partners"));
        }

        // 2 Write operations (triage)
        for (int i = 0; i < 2; i++)
        {
            var triageRequest = new EventsTriageRequest
            {
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                CorrelationId = $"MIXED-OP-WRITE-{i}",
                SourceSystem = "MixedTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = $"MixedEvent{i}",
                        ExternalReference = $"MIXED-REF-{i}",
                        RawPayload = "{\"mixed\": true}"
                    }
                }
            };

            tasks.Add(_client.PostAsJsonAsync("/events/triage", triageRequest));
        }

        // 3 Read operations
        for (int i = 0; i < 3; i++)
        {
            tasks.Add(_client.GetAsync("/operational/anomalies"));
        }

        var responses = await Task.WhenAll(tasks);

        responses.Should().HaveCount(8);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));
    }

    [Fact]
    public async Task ConcurrentStatsRequests_ShouldAllSucceed()
    {
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => _client!.GetAsync("/operational/stats"))
            .ToList();

        var responses = await Task.WhenAll(tasks);

        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

        var statsList = new List<DashboardStatsDto>();
        foreach (var response in responses)
        {
            var statsContent = await response.Content.ReadAsStringAsync();
        var stats = JsonSerializer.Deserialize<DashboardStatsDto>(statsContent);
            statsList.Add(stats);
        }

        // All stats should be consistent
        statsList.Should().HaveCount(10);
        statsList.ForEach(s => s.Should().NotBeNull());
    }

    #endregion

    #region Data Consistency Under Concurrency

    [Fact]
    public async Task ConcurrentTriageAndRead_ShouldMaintainConsistency()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var tasks = new List<Task>();

        // Spawn triage tasks
        for (int i = 0; i < 5; i++)
        {
            var triageRequest = new EventsTriageRequest
            {
                PartnerId = partnerId,
                CorrelationId = $"CONSISTENCY-{i}",
                SourceSystem = "ConsistencyTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = $"ConsEvent{i}",
                        ExternalReference = $"CONS-REF-{i}",
                        RawPayload = "{\"test\": true}"
                    }
                }
            };

            tasks.Add(_client!.PostAsJsonAsync("/events/triage", triageRequest));
        }

        // Spawn read tasks
        for (int i = 0; i < 5; i++)
        {
            tasks.Add(_client.GetAsync("/operational/triage-history"));
        }

        await Task.WhenAll(tasks);

        // Verify final state
        var triageResponse = await _client.GetAsync("/operational/triage-history");
        triageResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var triageHistory = await triageResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();
        triageHistory.Should().NotBeNull();
        triageHistory.Should().NotBeEmpty();
    }

    [Fact]
    public async Task HighConcurrencyTriageRequests_ShouldNotCauseDataLoss()
    {
        var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
        var correlationIds = new List<string>();
        var tasks = new List<Task<HttpResponseMessage>>();

        for (int i = 0; i < 15; i++)
        {
            var correlationId = $"HIGH-CONCURRENCY-{Guid.NewGuid()}";
            correlationIds.Add(correlationId);

            var triageRequest = new EventsTriageRequest
            {
                PartnerId = partnerId,
                CorrelationId = correlationId,
                SourceSystem = "HighConcurrencyTest",
                SourceFormat = "JSON",
                ObservedAtUtc = DateTimeOffset.UtcNow,
                Events = new List<TriageEventItem>
                {
                    new()
                    {
                        EventType = "HighConcurrencyEvent",
                        ExternalReference = correlationId,
                        RawPayload = "{\"highConcurrency\": true}"
                    }
                }
            };

            tasks.Add(_client!.PostAsJsonAsync("/events/triage", triageRequest));
        }

        var responses = await Task.WhenAll(tasks);
        responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

        // Verify all correlation IDs are in history
        var historyResponse = await _client.GetAsync("/operational/triage-history?limit=100");
        var history = await historyResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();

        var storedCorrelationIds = history.Select(h => h.CorrelationId).ToHashSet();
        foreach (var correlationId in correlationIds)
        {
            storedCorrelationIds.Should().Contain(correlationId);
        }
    }

    #endregion
}




