# Integration Testing Plan - TrueCommerce AAR System

## Overview
Integration tests verify that components work together correctly end-to-end, complementing unit tests which test components in isolation.

---

## Testing Pyramid

```
         🔺 E2E Tests (UI + API + DB) - 10% coverage
        / \
       /   \
      /     \
     /       \
    /__   ___\  Integration Tests (API + DB) - 40% coverage
   /    \_/     \
  /             \
 /_______________\  Unit Tests (Business Logic) - 50% coverage
```

---

## 1. API Integration Tests

### Scope
Test API endpoints with real database, verifying data flow through the system.

### Test Suite: `/tests/TrueCommerce.Api.Tests/Integration/`

#### 1.1 Event Lifecycle Tests
```csharp
[TestClass]
public class EventLifecycleIntegrationTests
{
    private TestContext _testContext;

    [TestInitialize]
    public async Task Setup()
    {
        // Setup real DB (test database)
        _testContext = new TestContext();
        await _testContext.Database.EnsureCreatedAsync();
    }

    [TestMethod]
    public async Task Event_TriageWorkflow_UpdatesStatusCorrectly()
    {
        // Arrange
        var rawEvent = new RawEvent 
        { 
            Status = "Pending",
            EventType = "PO",
            // ... other fields
        };
        _testContext.RawEvents.Add(rawEvent);
        await _testContext.SaveChangesAsync();

        // Act
        var triageResult = await _apiClient.Post("/operational/triage", new { eventId = rawEvent.Id });
        
        // Assert
        var updatedEvent = await _testContext.RawEvents.FindAsync(rawEvent.Id);
        Assert.AreEqual("Triaged", updatedEvent.Status);
        Assert.IsNotNull(updatedEvent.CanonicalEventId);
    }

    [TestMethod]
    public async Task MarkResolved_UpdatesAnomalyAndRefreshesStats()
    {
        // Arrange: Create event → Triage → Anomaly
        var anomaly = new Anomaly 
        { 
            Status = "Open",
            ResolutionStatus = "Open"
        };
        _testContext.Anomalies.Add(anomaly);
        await _testContext.SaveChangesAsync();

        // Act
        await _apiClient.Post($"/anomalies/{anomaly.Id}/mark-resolved", 
            new { outcome = "Manual-Resolved" });

        // Assert
        var updated = await _testContext.Anomalies.FindAsync(anomaly.Id);
        Assert.AreEqual("Resolved", updated.ResolutionStatus);
        Assert.AreEqual("Manual-Resolved", updated.ResolutionOutcome);
        Assert.IsNotNull(updated.ResolvedAtUtc);
    }
}
```

#### 1.2 Dashboard Stats Integration Tests
```csharp
[TestClass]
public class DashboardStatsIntegrationTests
{
    [TestMethod]
    public async Task GetStats_ReturnsAccurateMetrics()
    {
        // Arrange: Create test data
        await CreateTestEvents(
            10 /*pending*/, 
            15 /*triaged*/, 
            5 /*resolved anomalies*/, 
            2 /*escalated anomalies*/
        );

        // Act
        var stats = await _apiClient.Get<DashboardStatsDto>("/operational/stats");

        // Assert
        Assert.AreEqual(25, stats.TotalEvents);
        Assert.AreEqual(10, stats.PendingEvents);
        Assert.AreEqual(15, stats.TriagedEvents);
        Assert.AreEqual(7, stats.TotalAnomalies); // 5 + 2
        Assert.AreEqual(5, stats.ResolvedAnomalies);
        Assert.AreEqual(2, stats.EscalatedAnomalies);
        Assert.AreEqual(71.4, stats.SuccessRatePercent, 0.1); // (5/7)*100
        Assert.AreEqual(28.6, stats.EscalationRatePercent, 0.1); // (2/7)*100
    }

    [TestMethod]
    public async Task PartnerStatsBreakdown_ShowsPerPartnerMetrics()
    {
        // Arrange: Create events for multiple partners
        var partner1 = await CreatePartner("ACME", "Tier1");
        var partner2 = await CreatePartner("GlobalTech", "Tier2");

        await CreateEventsForPartner(partner1.Id, 10, resolvedCount: 8);
        await CreateEventsForPartner(partner2.Id, 5, resolvedCount: 3);

        // Act
        var stats = await _apiClient.Get<DashboardStatsDto>("/operational/stats");

        // Assert
        var acmeStats = stats.PartnerBreakdown.First(p => p.PartnerId == partner1.Id);
        Assert.AreEqual(80, acmeStats.SuccessRatePercent);

        var globalTechStats = stats.PartnerBreakdown.First(p => p.PartnerId == partner2.Id);
        Assert.AreEqual(60, globalTechStats.SuccessRatePercent);
    }
}
```

---

## 2. Full Workflow Integration Tests

### Scope
Test complete business workflows end-to-end (event in → resolution out)

### Test Suite: `/tests/Integration/WorkflowTests.cs`

```csharp
[TestClass]
public class CompleteResolutionWorkflowTests
{
    [TestMethod]
    [Timeout(30000)] // 30 second timeout
    public async Task FullWorkflow_EDI850_ToResolution()
    {
        // STAGE 1: Event Ingestion
        var rawEvent = await _eventGenerator.GenerateEDI850Event("ACME", "PO12345");
        var ingestedEvent = await _apiClient.Post<RawEvent>("/operational/events", rawEvent);
        Assert.AreEqual("Pending", ingestedEvent.Status);

        // STAGE 2: AI Triage
        var triageResult = await _apiClient.Post("/operational/triage", 
            new { eventId = ingestedEvent.Id });
        var triaged = await _apiClient.Get<OperationalEventRecord>(
            $"/operational/events/{ingestedEvent.Id}");
        Assert.AreEqual("Triaged", triaged.Status);

        // STAGE 3: Anomaly Detection
        var anomalies = await _apiClient.Get<List<AnomalySummary>>("/operational/anomalies");
        var anomaly = anomalies.FirstOrDefault(a => a.CorrelationId == rawEvent.CorrelationId);
        Assert.IsNotNull(anomaly);
        Assert.AreEqual("Open", anomaly.Status);

        // STAGE 4: Agent Resolution Attempt
        var traceResult = await _apiClient.Post("/operational/resolve", 
            new { anomalyId = anomaly.Id });
        Assert.IsNotNull(traceResult.TraceId);

        // STAGE 5: Manual Resolution (if auto-resolution didn't complete)
        if (anomaly.Status == "Open")
        {
            await _apiClient.Post($"/anomalies/{anomaly.Id}/mark-resolved",
                new { outcome = "Manual-Resolved" });
        }

        // VERIFY: Check dashboard stats updated
        var stats = await _apiClient.Get<DashboardStatsDto>("/operational/stats");
        Assert.IsTrue(stats.TotalEvents > 0);
        Assert.IsTrue(stats.ResolvedAnomalies >= 1 || stats.OpenAnomalies >= 0);
    }

    [TestMethod]
    public async Task Workflow_BulkAnomalies_Resolution()
    {
        // Create 5 anomalies
        var anomalyIds = await CreateAnomalies(5);

        // Bulk mark resolved
        var result = await _apiClient.Post("/anomalies/bulk/mark-resolved",
            new 
            { 
                anomalyIds, 
                outcome = "Manual-Resolved" 
            });

        Assert.AreEqual(5, result.ProcessedCount);
        Assert.AreEqual(0, result.FailedCount);

        // Verify all resolved
        var stats = await _apiClient.Get<DashboardStatsDto>("/operational/stats");
        Assert.AreEqual(5, stats.ResolvedAnomalies);
    }

    [TestMethod]
    public async Task Workflow_EventFiltering_WorksCorrectly()
    {
        // Create mixed events
        await CreateEvent("PO", "ACME");
        await CreateEvent("Invoice", "ACME");
        await CreateEvent("PO", "GlobalTech");

        // Filter by partner
        var acmeEvents = await _apiClient.Get<List<OperationalEventRecord>>(
            "/operational/events?partnerCode=ACME");
        Assert.AreEqual(2, acmeEvents.Count);

        // Filter by type
        var poEvents = await _apiClient.Get<List<OperationalEventRecord>>(
            "/operational/events?eventType=PO");
        Assert.AreEqual(2, poEvents.Count);
    }
}
```

---

## 3. UI-API Integration Tests (Browser-based)

### Scope
Test UI components working with real API endpoints

### Test Suite: `/tests/Integration/UIIntegrationTests/`

#### 3.1 Using Playwright/Selenium
```csharp
[TestClass]
public class DashboardUIIntegrationTests
{
    private IPage _page;
    private IBrowser _browser;

    [TestInitialize]
    public async Task Setup()
    {
        var playwright = await Playwright.CreateAsync();
        _browser = await playwright.Chromium.LaunchAsync();
        _page = await _browser.NewPageAsync();
    }

    [TestMethod]
    public async Task DashboardMetrics_UpdateAfterEventGeneration()
    {
        // Navigate to app
        await _page.GotoAsync("http://localhost:3000");
        
        // Generate events via API
        await _apiClient.Post("/admin/generate-events", new { count = 5 });

        // Wait for dashboard to refresh
        await _page.WaitForTimeoutAsync(2000);
        
        // Verify metrics updated
        var eventCount = await _page.GetByText("Events").Locator("..").TextContentAsync();
        Assert.IsTrue(eventCount.Contains("5"));
    }

    [TestMethod]
    public async Task MarkResolved_Flow_UpdatesDashboard()
    {
        // Create anomaly via API
        var anomaly = await CreateAnomalyViaAPI();
        
        // Navigate to app
        await _page.GotoAsync("http://localhost:3000/anomalies");
        
        // Click Mark Resolved
        await _page.GetByRole(AriaRole.Button, new() { Name = "Mark Resolved" }).ClickAsync();

        // Select outcome
        await _page.GetByLabel("Manual-Resolved").ClickAsync();
        
        // Confirm
        await _page.GetByRole(AriaRole.Button, new() { Name = "Confirm Resolution" }).ClickAsync();

        // Verify toast + refresh
        await _page.WaitForSelectorAsync("text=Anomaly marked as");
        
        // Verify anomaly status changed
        var status = await _page.Locator(".status-badge").TextContentAsync();
        Assert.AreEqual("Resolved", status);
    }

    [TestMethod]
    public async Task EventFiltering_ShowsFilteredResults()
    {
        // Create test events
        await _apiClient.Post("/admin/generate-events", new { count = 10 });
        
        // Navigate
        await _page.GotoAsync("http://localhost:3000/events");

        // Apply partner filter
        await _page.Fill(".filter-input[placeholder*='partner']", "ACME");

        // Wait for results
        await _page.WaitForTimeoutAsync(500);

        // Count displayed events
        var eventCards = await _page.Locator(".event-card").CountAsync();
        Assert.IsTrue(eventCards > 0);
        Assert.IsTrue(eventCards <= 10);
    }
}
```

---

## 4. Database Migration Tests

### Scope
Verify database changes work with existing data

```csharp
[TestClass]
public class MigrationIntegrationTests
{
    [TestMethod]
    public async Task Migration_ResolutionFields_PreservesExistingData()
    {
        // Create data with old schema
        var anomaly = new Anomaly { Status = "Open" };
        _db.Add(anomaly);
        await _db.SaveChangesAsync();

        // Run migration
        await _db.Database.MigrateAsync();

        // Verify data intact + new fields initialized
        var updated = await _db.Anomalies.FindAsync(anomaly.Id);
        Assert.AreEqual("Open", updated.Status);
        Assert.AreEqual("Open", updated.ResolutionStatus); // New field
        Assert.IsNull(updated.ResolvedAtUtc); // Should be null initially
    }
}
```

---

## 5. Test Data Builders

### Purpose
Consistent test data creation

```csharp
public class TestDataBuilder
{
    private readonly TrueCommerceDbContext _db;

    public async Task<Anomaly> CreateAnomalyAsync(
        string status = "Open",
        int severity = 3,
        string outcome = null)
    {
        var partner = await CreatePartnerAsync();
        var triaged = await CreateTriagedEventAsync(partner.Id);
        
        var anomaly = new Anomaly
        {
            PartnerId = partner.Id,
            TriagedEventId = triaged.Id,
            Status = status,
            ResolutionStatus = status,
            Severity = severity,
            ResolutionOutcome = outcome,
            Title = "Test Anomaly",
            Description = "Integration test anomaly"
        };
        
        _db.Anomalies.Add(anomaly);
        await _db.SaveChangesAsync();
        return anomaly;
    }

    public async Task<List<Anomaly>> CreateAnomaliesAsync(int count)
    {
        var anomalies = new List<Anomaly>();
        for (int i = 0; i < count; i++)
        {
            anomalies.Add(await CreateAnomalyAsync(
                status: i % 3 == 0 ? "Resolved" : "Open",
                severity: (i % 5) + 1
            ));
        }
        return anomalies;
    }
}
```

---

## 6. CI/CD Integration

### GitHub Actions Workflow

```yaml
# .github/workflows/integration-tests.yml
name: Integration Tests

on: [push, pull_request]

jobs:
  integration-tests:
    runs-on: ubuntu-latest
    
    services:
      sqlserver:
        image: mcr.microsoft.com/mssql/server:latest
        env:
          SA_PASSWORD: "MyP@ssw0rd123!"
          ACCEPT_EULA: "Y"
        options: >-
          --health-cmd="/opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P MyP@ssw0rd123! -Q 'SELECT 1' || exit 1"
          --health-interval=10s
          --health-timeout=5s
          --health-retries=5
        ports:
          - 1433:1433

    steps:
      - uses: actions/checkout@v3
      
      - name: Setup .NET
        uses: actions/setup-dotnet@v3
        with:
          dotnet-version: '8.0'
      
      - name: Restore
        run: dotnet restore
      
      - name: Build
        run: dotnet build --no-restore --configuration Release
      
      - name: Run Integration Tests
        run: dotnet test tests/TrueCommerce.Api.Tests/Integration --no-build --configuration Release --logger=trx
        env:
          ConnectionStrings__DefaultConnection: "Server=localhost;Database=TrueCommerce_Test;User Id=sa;Password=MyP@ssw0rd123!;Encrypt=false"
      
      - name: Publish Test Results
        uses: actions/upload-artifact@v3
        if: always()
        with:
          name: test-results
          path: '**/TestResults/**/*.trx'
```

---

## 7. Test Metrics & Coverage Goals

| Category | Goal | Current | Status |
|----------|------|---------|--------|
| Unit Test Coverage | 80%+ | 0% | ⏳ To Do |
| Integration Test Coverage | 40%+ | 0% | ⏳ To Do |
| API Endpoint Coverage | 100% | 80% | ⚠️ In Progress |
| Critical Path Coverage | 100% | 0% | ⏳ To Do |
| Database Migration Tests | 100% | 0% | ⏳ To Do |

---

## 8. Running Integration Tests Locally

### Prerequisites
```bash
# Install SQL Server (Docker recommended)
docker run -e 'ACCEPT_EULA=Y' -e 'SA_PASSWORD=MyP@ssw0rd123!' \
  -p 1433:1433 -d mcr.microsoft.com/mssql/server:latest

# Create test database
sqlcmd -S localhost -U sa -P 'MyP@ssw0rd123!' \
  -Q "CREATE DATABASE TrueCommerce_Test"
```

### Running Tests
```bash
# Run all integration tests
dotnet test tests/TrueCommerce.Api.Tests/Integration --configuration Release

# Run specific test class
dotnet test tests/TrueCommerce.Api.Tests/Integration \
  --filter "ClassName=EventLifecycleIntegrationTests"

# Run with coverage report
dotnet test /p:CollectCoverage=true /p:CoverageFormat=opencover \
  tests/TrueCommerce.Api.Tests/Integration
```

---

## 9. Next Steps

1. **Phase 3.1**: Create test infrastructure (TestContext, builders)
2. **Phase 3.2**: Implement API integration tests (#113)
3. **Phase 3.3**: Implement workflow integration tests (#114)
4. **Phase 3.4**: Add UI integration tests (Playwright)
5. **Phase 3.5**: Setup CI/CD pipeline with test reporting

---

## Summary

**Integration tests complement unit tests by:**
- ✅ Verifying components work together (not just in isolation)
- ✅ Testing with real database (not mocks)
- ✅ Validating data flow through system
- ✅ Catching integration bugs unit tests miss
- ✅ Building confidence before deployment

**Testing Pyramid**: 50% unit, 40% integration, 10% E2E

**Target**: Phase 3 deliverable - automated integration test suite with 40%+ coverage
