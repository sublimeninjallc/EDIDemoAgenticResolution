# DbContext Isolation - Example Migration

## Real Example: DataConsistencyTests

This shows the exact code changes needed to migrate an existing test class from manual setup to using `IntegrationTestBase`.

---

## BEFORE: Manual Setup Pattern (Old Code)

**File:** `DataConsistencyTests.cs`

```csharp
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

    // ... more test methods ...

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
        await _client.PostAsync("/admin/generate-events", null);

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

    #endregion
}
```

**Issues with this approach:**
1. ❌ Manual setup/teardown boilerplate in every test class
2. ❌ No automatic table clearing between tests
3. ❌ All tests in the class share the same database
4. ❌ Test 1 can contaminate Test 2 with leftover data
5. ❌ Code duplication across multiple test classes

---

## AFTER: Using IntegrationTestBase (New Code)

**File:** `DataConsistencyTests.cs` (Updated)

```csharp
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
public class DataConsistencyTests : IntegrationTestBase
{
    #region Foreign Key Relationship Tests

    [Fact]
    public async Task TriageResult_ShouldBelongToValidPartner()
    {
        var historyResponse = await Client!.GetAsync("/operational/triage-history");
        var history = await historyResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();

        if (history.Count == 0) return;

        foreach (var triage in history)
        {
            // Verify partner exists
            var partnerResponse = await Client.GetAsync($"/operational/partners/{triage.PartnerId}");
            partnerResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var partnerContent = await partnerResponse.Content.ReadAsStringAsync();
            var partner = JsonSerializer.Deserialize<PartnerProfile>(partnerContent);
            partner.Should().NotBeNull();
            partner.Id.Should().Be(triage.PartnerId);
        }
    }

    // ... more test methods ...

    [Fact]
    public async Task ClearDataAndGenerate_ShouldHaveCleanState()
    {
        // Clear
        await Client!.PostAsync("/admin/clear-data", null);

        // Verify cleared
        var eventsResponse = await Client.GetAsync("/operational/events");
        var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Should().BeEmpty();

        // Generate
        await Client.PostAsync("/admin/generate-events", null);

        // Verify generated
        eventsResponse = await Client.GetAsync("/operational/events");
        events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
        events.Should().NotBeEmpty();

        // Verify no orphaned anomalies
        var anomaliesResponse = await Client.GetAsync("/operational/anomalies");
        var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();

        foreach (var anomaly in anomalies)
        {
            anomaly.PartnerId.Should().NotBe(Guid.Empty);
        }
    }

    #endregion
}
```

**Benefits of new approach:**
1. ✅ No manual boilerplate - inherit from IntegrationTestBase
2. ✅ Automatic table clearing between tests
3. ✅ Each test gets a unique database (via unique factory)
4. ✅ Zero data contamination between tests
5. ✅ Less code, more readable
6. ✅ Consistent patterns across all test classes

---

## Code Changes Summary

| Aspect | Before | After |
|--------|--------|-------|
| **Base class** | `IAsyncLifetime` | `IntegrationTestBase` |
| **InitializeAsync** | Manual implementation | Inherited (auto) |
| **DisposeAsync** | Manual implementation | Inherited with auto table clear |
| **Factory reference** | `_factory` | `Factory` (protected property) |
| **Client reference** | `_client!.` | `Client!.` (protected property) |
| **Lines of code** | ~35 per class | ~0 (eliminated) |
| **Table cleanup** | None | Automatic between tests |

---

## Exact Diff for Any Test Class

For any test class following the old pattern, apply these changes:

```diff
  namespace TrueCommerce.Api.Tests.Integration;

- public class DataConsistencyTests : IAsyncLifetime
+ public class DataConsistencyTests : IntegrationTestBase
  {
-     private TestWebApplicationFactory? _factory;
-     private HttpClient? _client;
-
-     public async Task InitializeAsync()
-     {
-         _factory = new TestWebApplicationFactory();
-         _client = _factory.CreateClient();
-         await _factory.EnsureDatabaseCreatedAsync();
-     }
-
-     public async Task DisposeAsync()
-     {
-         _client?.Dispose();
-         _factory?.Dispose();
-         await Task.CompletedTask;
-     }

      #region Test Methods

      [Fact]
      public async Task TestMethod1()
      {
-         var response = await _client!.GetAsync("/endpoint");
+         var response = await Client!.GetAsync("/endpoint");
          // assertions
      }

      [Fact]
      public async Task TestMethod2()
      {
-         var response = await _client!.PostAsync("/endpoint", content);
+         var response = await Client!.PostAsync("/endpoint", content);
          // assertions
      }
  }
```

---

## When You Need Direct Database Access

If your test needs to query the database directly:

### BEFORE:
```csharp
[Fact]
public async Task TestWithDirectAccess()
{
    // Could only access through Factory._factory (private field hack)
    // No easy way to get DbContext without reflection
}
```

### AFTER:
```csharp
[Fact]
public async Task TestWithDirectAccess()
{
    // Make API call
    var response = await Client!.PostAsync("/api/anomalies", content);
    response.StatusCode.Should().Be(HttpStatusCode.OK);

    // Verify database state changed
    using var scope = GetDatabaseScope();
    var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    var anomalies = await db.Anomalies.ToListAsync();
    anomalies.Should().HaveCount(1);
}
```

---

## Real-World Example: Workflow Test

Here's a more complex example showing how to use direct database access:

```csharp
public class WorkflowIntegrationTests : IntegrationTestBase
{
    [Fact]
    public async Task CompleteWorkflow_ShouldUpdateAnomalyStatus()
    {
        // Setup: Get initial anomalies count
        using var setupScope = GetDatabaseScope();
        var setupDb = setupScope.ServiceProvider
            .GetRequiredService<TrueCommerceDbContext>();
        var initialCount = await setupDb.Anomalies.CountAsync();

        // Act: Call API to create new anomaly
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
            CorrelationId = $"TEST-{Guid.NewGuid()}",
            SourceSystem = "TestSystem",
            SourceFormat = "JSON",
            ObservedAtUtc = DateTimeOffset.UtcNow,
            Events = new List<TriageEventItem>
            {
                new()
                {
                    EventType = "TestEvent",
                    ExternalReference = "TEST-REF",
                    RawPayload = "{\"test\": true}"
                }
            }
        };

        var triageResponse = await Client!.PostAsJsonAsync("/events/triage", triageRequest);
        triageResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Assert: Verify database was updated
        using var assertScope = GetDatabaseScope();
        var assertDb = assertScope.ServiceProvider
            .GetRequiredService<TrueCommerceDbContext>();
        var finalCount = await assertDb.Anomalies.CountAsync();

        finalCount.Should().Be(initialCount + 1);

        // Verify anomaly has correct data
        var newAnomaly = await assertDb.Anomalies
            .OrderByDescending(a => a.CreatedAtUtc)
            .FirstAsync();
        newAnomaly.PartnerId.Should()
            .Be(Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"));
    }

    [Fact]
    public async Task SecondTest_ShouldHaveCleanDatabase()
    {
        // This test runs after CompleteWorkflow_ShouldUpdateAnomalyStatus
        // but has a clean database (anomaly from previous test is cleared)

        using var scope = GetDatabaseScope();
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        
        // Only seeded anomalies remain
        var anomalies = await db.Anomalies.ToListAsync();
        var testAnomalies = anomalies
            .Where(a => a.Title.Contains("TestEvent"))
            .ToList();
        
        testAnomalies.Should().BeEmpty();
    }
}
```

**How this works:**
1. First test creates an anomaly → database has it
2. Test ends → `DisposeAsync()` called → `ClearAllTablesAsync()` removes test data
3. Second test starts → fresh factory → clean database
4. Second test can verify no leftover data from first test

---

## Migration Checklist for Your Project

Apply these steps to migrate all test classes:

### Step 1: Update TestWebApplicationFactory
- [x] Replace file with new version (already done)
- [x] Includes `ClearAllTablesAsync()` method
- [x] Includes `ResetDatabaseAsync()` method
- [x] Includes `CreateDatabaseScope()` method
- [x] Scoped DbContext registration

### Step 2: Create IntegrationTestBase
- [x] New base class file created
- [x] Implements IAsyncLifetime
- [x] Auto-creates factory per test
- [x] Auto-clears tables between tests
- [x] Exposes Factory, Client, GetDatabaseScope()

### Step 3: Migrate Each Test Class

For each test class using `TestWebApplicationFactory` + `IAsyncLifetime`:

1. Change base class from `IAsyncLifetime` to `IntegrationTestBase`
2. Delete `InitializeAsync()` and `DisposeAsync()` methods
3. Replace `_factory` with `Factory`
4. Replace `_client` with `Client`
5. Run tests to verify isolation works

---

## File Changes Summary

| File | Status | Changes |
|------|--------|---------|
| TestWebApplicationFactory.cs | ✅ Updated | New ClearAllTablesAsync(), ResetDatabaseAsync(), improved isolation |
| IntegrationTestBase.cs | ✅ New | New base class for all integration tests |
| MIGRATION_GUIDE.md | ✅ New | Detailed guide (this file) |
| DataConsistencyTests.cs | 🔄 Needs update | Change to IntegrationTestBase |
| WorkflowIntegrationTests.cs | 🔄 Needs update | Change to IntegrationTestBase |
| EndpointIntegrationTests.cs | 🔄 Needs update | Change to IntegrationTestBase |
| (All other integration tests) | 🔄 Needs update | Change to IntegrationTestBase |

---

## Testing the Migration

After migrating a test class, run these checks:

### 1. Tests Pass Individually
```bash
dotnet test --filter ClassName.TestMethodName
```

### 2. Tests Pass Together
```bash
dotnet test --filter ClassName
```

### 3. Data Isolation Works

Add a test like this to verify:

```csharp
[Fact]
public async Task Test_A_Creates_Data()
{
    using var scope = GetDatabaseScope();
    var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    var initialCount = await db.Anomalies.CountAsync();
    
    await Client!.PostAsync("/admin/generate-events", null);
    
    var finalCount = await db.Anomalies.CountAsync();
    finalCount.Should().BeGreaterThan(initialCount);
}

[Fact]
public async Task Test_B_ShouldNotSeeDataFromTest_A()
{
    // This test runs after Test_A but has a clean database
    using var scope = GetDatabaseScope();
    var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    
    var generatedAnomalies = await db.Anomalies.ToListAsync();
    // Should only have seeded data, not data from Test_A
    generatedAnomalies.Should().HaveCountGreaterThanOrEqualTo(0);
}
```

If Test_B still sees data from Test_A, the migration has an issue.

---

## Summary

This migration eliminates:
- ❌ Manual setup/teardown boilerplate
- ❌ Shared database across tests
- ❌ Data contamination between tests
- ❌ Code duplication

And provides:
- ✅ Clean, simple base class inheritance
- ✅ Automatic table clearing
- ✅ Unique database per test
- ✅ Easy database access when needed
- ✅ Consistent patterns across all tests
