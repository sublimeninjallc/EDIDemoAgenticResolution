# Integration Tests - Remaining Issues (Post Port Fix)

## Status: Port 5097 vs 5000 - FIXED ✓

The port mismatch has been addressed in the configuration. However, **4 critical test infrastructure issues remain** that will cause flakiness and test failures.

---

## Critical Issue #1: No Test Parallelization Control (Most Critical)

### Root Cause
Only 1 out of 7 integration test classes uses xUnit's `[Collection]` attribute for test isolation:
- ✓ `AnomalyResolutionE2ETests.cs` - **Has** `[Collection("E2ETests")]`
- ✗ `EndpointIntegrationTests.cs` - **Missing** collection
- ✗ `WorkflowIntegrationTests.cs` - **Missing** collection  
- ✗ `DataConsistencyTests.cs` - **Missing** collection
- ✗ `ConcurrencyTests.cs` - **Missing** collection
- ✗ `PerformanceTests.cs` - **Missing** collection
- ✗ `OperationalControllerIntegrationTests.cs` - **Missing** collection

### Failure Scenario
```
Test Execution Timeline (2 parallel workers):
───────────────────────────────────────────
Worker 1                          Worker 2
───────────────────────────────────────────
InitializeAsync()                 InitializeAsync()
  Create DB: TrueCommerceTest-xxx    Create DB: TrueCommerceTest-yyy
  Seed Partners                      Seed Partners
TestMethod1()                      TestMethod1()
  ✓ Calls /admin/reset-data          ✓ Calls /admin/reset-data
TestMethod2()                        Calls /operational/partners
  Calls /operational/partners      
  ✗ FAILURE: Expects 2 partners,   ✗ FAILURE: Expects 2 partners,
    finds 4 (2 from own run +         finds duplicates from
    2 from worker 1's seeding)        worker 1's seeding
```

### Impact
- **Intermittent failures** when tests run in parallel (CI/CD)
- Tests pass when run individually or sequentially
- Difficult to debug because failures are non-deterministic

### Current Code Pattern (Incorrect)
```csharp
// EndpointIntegrationTests.cs - LINE 18
public class EndpointIntegrationTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;  // ← Shared across ALL tests
    
    public async Task InitializeAsync()
    {
        _factory = new TestWebApplicationFactory();
        _client = _factory.CreateClient();
        await _factory.EnsureDatabaseCreatedAsync();  // ← DB created but NOT isolated
    }
}
```

### Required Fix
```csharp
// Add Collection attribute to prevent parallel execution
[Collection("Integration Tests - Sequential")]  // ← ADD THIS LINE
public class EndpointIntegrationTests : IAsyncLifetime
{
    // ... rest of code unchanged
}

// Also create CollectionDefinition
[CollectionDefinition("Integration Tests - Sequential", DisableParallelization = true)]
public class IntegrationTestsCollection
{
    // This class has no code, just serves as collector for tests
}
```

**Status**: MUST FIX BEFORE CI/CD INTEGRATION

---

## Critical Issue #2: DbContext Change Tracker Not Cleared

### Root Cause
WebApplicationFactory creates a ServiceProvider with Scoped DbContext, but the factory instance itself is reused for all test methods in a class. EF Core change tracker retains state between test methods.

### Failure Scenario
```csharp
[Fact]
public async Task GetPartners_ShouldReturn200()
{
    // Test 1: Creates 2 Partner entities, tracked by DbContext
    var response = await _client.GetAsync("/operational/partners");
    var partners = await response.Content.ReadAsAsync<List<PartnerProfile>>();
    // partners = { Partner1, Partner2 }
    // DbContext still has them tracked in memory
}

[Fact]
public async Task GetPartner_WithValidId_ShouldReturn200()
{
    // Test 2: Uses SAME DbContext instance from factory
    var response = await _client.GetAsync("/operational/partners");
    var partners = await response.Content.ReadAsAsync<List<PartnerProfile>>();
    // ✗ FAILURE: partners = { Partner1, Partner2, Partner1_Cached, Partner2_Cached }
    // Duplicates from change tracker!
}
```

### Why It Happens
- Each test gets a new `DbContext` scope when calling the API
- But the in-memory database backing the factory is persistent
- EF Core's query cache and navigation property tracking cause duplicates
- `_factory.Dispose()` in DisposeAsync() doesn't clear the database

### Current Code (Incomplete Cleanup)
```csharp
// TestWebApplicationFactory.cs - LINES 68-76
public async Task ResetDatabase()
{
    using (var scope = Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        await db.Database.EnsureDeletedAsync();     // ← Deletes in-memory DB
        await db.Database.EnsureCreatedAsync();     // ← Recreates it
    }
    // ← But no SeedData.Initialize() call!
    // Partners are LOST, but old DbContext instances still reference them
}
```

### Required Fix
```csharp
// Modify EndpointIntegrationTests.DisposeAsync()
public async Task DisposeAsync()
{
    _client?.Dispose();
    
    // ← ADD THIS: Reset database after each test method
    if (_factory != null)
    {
        await _factory.ResetDatabase();  // Now properly implemented
        _factory.Dispose();
    }
    
    await Task.CompletedTask;
}

// Also modify TestWebApplicationFactory.ResetDatabase()
public async Task ResetDatabase()
{
    using (var scope = Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
        
        // ← ADD THIS: Re-seed partners
        SeedData.Initialize(db);
    }
}
```

**Status**: MUST FIX - Causes duplicate data errors

---

## Critical Issue #3: EventBroadcaster HTTP Client Configuration

### Root Cause
EventBroadcaster is configured to make real HTTP calls to `localhost:5000`, but in test environment:
1. WebApplicationFactory starts app on random port (not 5000)
2. Tests don't actually start the server on port 5000
3. EventBroadcaster attempts to call non-existent endpoint

### Code Pattern (Line 234 & 282 in EventBroadcaster.cs)
```csharp
private async Task<EventsTriageResponse?> CallTriageEndpointAsync(...)
{
    var httpClient = _httpClientFactory.CreateClient("TrueCommerceApi");
    // HttpClient is configured in Program.cs line 84-88:
    // .BaseAddress = new Uri("http://localhost:5000")
    // But this port doesn't exist in test environment!
    
    var response = await httpClient.PostAsync("/events/triage", content, cancellationToken);
    response.EnsureSuccessStatusCode();  // ← HttpRequestException here
}
```

### When It Fails
- **SyntheticEventPipelineE2ETests.cs**: Uses EventBroadcaster, will fail on HTTP calls
- **WorkflowIntegrationTests.cs**: If ShouldCreateAnomaly() returns true, attempts HTTP call
- Any test that triggers the `/admin/reset-data` → triage → resolve workflow

### Current HttpClient Setup (Lines 84-88 in Program.cs)
```csharp
builder.Services.AddHttpClient("TrueCommerceApi", client =>
{
    client.BaseAddress = new Uri("http://localhost:5000");  // ← HARDCODED for prod
    client.Timeout = TimeSpan.FromSeconds(30);
});
```

### Failure Scenario
```
EventBroadcaster starts, attempts to triage event:
→ CallTriageEndpointAsync()
→ httpClient.PostAsync("/events/triage", ...)
→ HttpRequestException: Unable to connect to localhost:5000
  (because WebApplicationFactory starts on random port, not 5000)
→ Test fails with connection refused
```

### Required Fix
```csharp
// Option 1: Use configuration-driven BaseAddress
builder.Services.AddHttpClient("TrueCommerceApi", (sp, client) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var baseAddress = config["HttpClients:TrueCommerceApi:BaseAddress"] 
        ?? "http://localhost:5000";
    client.BaseAddress = new Uri(baseAddress);
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Option 2: Mock EventBroadcaster in test environment
if (builder.Environment.IsEnvironment("Test") || 
    builder.Environment.IsDevelopment() && bool.TryParse(
        builder.Configuration["DisableSyntheticEvents"], out var disable) && disable)
{
    builder.Services.AddSingleton<IEventBroadcaster>(
        new MockEventBroadcaster());  // ← Mock that does nothing
}

// Option 3 (RECOMMENDED): Disable EventBroadcaster in tests entirely
if (!app.Environment.IsEnvironment("Test"))
{
    var broadcaster = app.Services.GetRequiredService<IEventBroadcaster>();
    await broadcaster.StartAsync();
}
```

**Status**: Likely causing E2E test failures

---

## Critical Issue #4: Audit Log and Data Accumulation

### Root Cause
ResetDataService.ClearTransactionalDataAsync() (lines 338-443) clears most data but:
1. **Partners are NEVER cleared** - they're seeded once and reused
2. **Audit logs accumulate** across test methods
3. When test counts data (e.g., "verify 10 logs exist"), it finds 20, 30, or more

### Code Pattern (Lines 349-434 in ResetDataService.cs)
```csharp
private async Task ClearTransactionalDataAsync()
{
    // Clears: ToolCallRecords, ResolutionTraces, Anomalies, TriagedEvents, 
    //         CanonicalEvents, RawEvents, BroadcasterSettings, AuditLogs
    
    // Does NOT clear: Partners  ← PROBLEM!
    
    // So after multiple test methods:
    // - Run 1: 2 Partners seeded
    // - Run 2: Same 2 Partners (good)
    // - Run 3: But if another test class already seeded, now 4 Partners!
}
```

### Failure Scenario
```csharp
[Fact]
public async Task GetAuditLogs_ShouldReturnOnlyCurrentLogs()
{
    var response1 = await _client.PostAsync("/admin/clear-data", null);
    var response2 = await _client.PostAsync("/admin/generate-events", null);
    var logs = await _client.GetAsync("/system/logs");
    
    // Expected: ~5 log entries (startup + clear + generate)
    // Actual: ~50 log entries (accumulated from previous tests!)
    // ✗ FAILURE: Assert.Equal(5, logs.Count) fails
}
```

### Impact
- Tests that validate log counts will fail
- Tests that iterate over all audit logs will be slower
- Database grows larger with each test run

### Required Fix
```csharp
// Option 1: Clear Partners too (aggressive)
private async Task ClearAllDataAsync()
{
    // ... existing clear code ...
    
    // ADD:
    if (dbContext.Partners != null)
    {
        var partners = await dbContext.Partners.ToListAsync();
        if (partners.Any())
        {
            dbContext.Partners.RemoveRange(partners);
        }
    }
    
    await dbContext.SaveChangesAsync();
    
    // Re-seed fresh partners
    SeedData.Initialize(dbContext);
}

// Option 2: Clear only AuditLogs between methods
public async Task ClearAuditLogsAsync()
{
    if (dbContext.AuditLogs != null)
    {
        var logs = await dbContext.AuditLogs.ToListAsync();
        if (logs.Any())
        {
            dbContext.AuditLogs.RemoveRange(logs);
            await dbContext.SaveChangesAsync();
        }
    }
}
```

**Status**: Causes data validation test failures

---

## Secondary Issue #5: Disposal Pattern Not Async-Safe

### Root Cause
WebApplicationFactory disposal can take time (flushes logs, closes connections), but DisposeAsync() calls Dispose() synchronously.

### Current Pattern (Incorrect)
```csharp
// TestWebApplicationFactory.cs - inherits from WebApplicationFactory
// Which implements IAsyncDisposable

// Tests do:
public async Task DisposeAsync()
{
    _client?.Dispose();
    _factory?.Dispose();  // ← Synchronous!
    await Task.CompletedTask;
}

// But should be:
public async ValueTask DisposeAsync()
{
    if (_client != null)
    {
        _client.Dispose();
    }
    
    if (_factory != null)
    {
        await _factory.DisposeAsync();  // ← Async disposal!
    }
}
```

### Impact
- Resources not fully released before next test
- Potential file handle leaks
- Log files not flushed, causing test log corruption

**Status**: Correctness issue, not immediate failure

---

## Summary Table

| Issue | Severity | Impact | Fix Time | Files Affected |
|-------|----------|--------|----------|-----------------|
| #1: No Collection Attribute | CRITICAL | Parallel test failures | 5 mins | 6 test classes |
| #2: DbContext Change Tracker | CRITICAL | Duplicate data errors | 10 mins | TestWebApplicationFactory |
| #3: HTTP Client Config | CRITICAL | E2E/Broadcasting failures | 15 mins | Program.cs, EventBroadcaster |
| #4: Data Accumulation | CRITICAL | Data validation failures | 10 mins | ResetDataService |
| #5: Async Disposal | HIGH | Resource leaks | 5 mins | All test classes |

---

## Implementation Roadmap

### Phase 1: Stop Parallel Execution (5 minutes)
1. Add `[Collection("Integration Tests")]` to all 6 test classes
2. Create CollectionDefinition with `DisableParallelization = true`
3. Verify tests still pass with `--no-parallel` flag

### Phase 2: Fix Data Isolation (15 minutes)
1. Modify `ResetDatabase()` to call `SeedData.Initialize(db)`
2. Add `await _factory.ResetDatabase()` before factory disposal
3. Fix async disposal pattern in test DisposeAsync()

### Phase 3: Fix HTTP Client (15 minutes)
1. Make HttpClient BaseAddress configurable
2. Add test environment check to disable EventBroadcaster
3. Update appsettings.Test.json with test-specific config

### Phase 4: Fix Data Accumulation (10 minutes)
1. Modify ClearTransactionalDataAsync() to clear AuditLogs
2. Optionally clear and re-seed Partners
3. Add smoke test for data accumulation

---

## Verification Commands

```bash
# Test 1: Run sequentially (should all pass)
dotnet test tests/TrueCommerce.Api.Tests/TrueCommerce.Api.Tests.csproj --logger "console;verbosity=normal"

# Test 2: Run with parallelization (will fail before fixes)
dotnet test tests/TrueCommerce.Api.Tests/TrueCommerce.Api.Tests.csproj --logger "console;verbosity=normal" -m:4

# Test 3: Run specific integration test class
dotnet test tests/TrueCommerce.Api.Tests/TrueCommerce.Api.Tests.csproj --filter "ClassName=EndpointIntegrationTests"

# Test 4: Check for connection exhaustion
netstat -an | findstr "5000" | wc -l  # Should be stable, not growing
```

---

## Files Requiring Changes

### Immediate Changes (Critical)
- [ ] `EndpointIntegrationTests.cs` - Add `[Collection]`, fix disposal
- [ ] `WorkflowIntegrationTests.cs` - Add `[Collection]`, fix disposal
- [ ] `DataConsistencyTests.cs` - Add `[Collection]`, fix disposal
- [ ] `ConcurrencyTests.cs` - Add `[Collection]`, fix disposal
- [ ] `PerformanceTests.cs` - Add `[Collection]`, fix disposal
- [ ] `OperationalControllerIntegrationTests.cs` - Add `[Collection]`, fix disposal
- [ ] `TestWebApplicationFactory.cs` - Fix ResetDatabase(), async disposal
- [ ] `ResetDataService.cs` - Fix ClearTransactionalDataAsync()
- [ ] `Program.cs` - Make HttpClient config test-aware

### New Files
- [ ] `TestCollectionDefinitions.cs` - Define Collection fixtures
- [ ] `appsettings.Test.json` - Test-specific configuration
