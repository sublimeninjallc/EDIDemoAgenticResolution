# Test Infrastructure Failure Analysis

## Executive Summary
The E2E and broadcast tests are failing due to four interconnected issues:
1. **Missing localhost:5000 dependency** - E2EWorkflowTests directly calls running API instead of using test factory
2. **DbContext isolation breakdown** - MockServiceScope creates separate in-memory database instances
3. **HttpClient timeout race conditions** - Async coordination failures between mock services and broadcaster
4. **Incorrect test fixture patterns** - Tests not using TestWebApplicationFactory consistently

---

## Root Cause Analysis

### Issue 1: E2EWorkflowTests Requires Running API (CRITICAL)
**File:** `tests/TrueCommerce.Api.Tests/Controllers/E2EWorkflowTests.cs`  
**Root Cause:** Static HttpClient hardcoded to `http://localhost:5000`, assumes API is running

**Evidence:**
- Line 17-18: `private static readonly HttpClient Client = new();` and `private const string BaseUrl = "http://localhost:5000";`
- Lines 26-36: `InitializeAsync()` tries to call POST to `/admin/reset-data` but catches exceptions silently
- Test infrastructure does NOT use `TestWebApplicationFactory`

**Failure Mode:** 
- `System.Net.Http.HttpRequestException: Connection refused on localhost:5000`
- Tests timeout waiting for API that isn't running
- Each test needs API to be manually started with `dotnet run`

**Impact:** Entire E2E test suite is non-functional in CI/CD pipelines without manual API startup

---

### Issue 2: DbContext Isolation Broken in SyntheticEventPipelineE2ETests
**File:** `tests/TrueCommerce.Api.Tests/Broadcasting/SyntheticEventPipelineE2ETests.cs`  
**Root Cause:** MockServiceScope and MockServiceScopeFactory create new DbContext instances that don't share in-memory database

**Evidence:**
- Lines 510-551: MockServiceScope implementation
- Line 534-536: Each scope creates a NEW DbContext with the SAME database name, but EF Core in-memory databases require SAME OPTIONS BUILDER instance, not just same name string
- Line 541: ServiceProvider returns MockScopeServiceProvider which only handles DbContext, not other services
- Line 31-34: Test creates its own DbContext for reading assertions

**The Problem:**
```csharp
// Test creates DbContext A with options for db-name "xyz"
var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
    .UseInMemoryDatabase("xyz")
    .Options;
_dbContext = new TrueCommerceDbContext(options);

// When broadcaster creates scope:
var options2 = new DbContextOptionsBuilder<TrueCommerceDbContext>()
    .UseInMemoryDatabase("xyz")  // SAME NAME but NEW OPTIONS BUILDER
    .Options;
_dbContext2 = new TrueCommerceDbContext(options2);  // SEPARATE IN-MEMORY DATABASE!
```

**Failure Mode:**
- EventBroadcaster saves to one in-memory database
- Test reads from a different in-memory database
- Assertions fail: "Expected anomalies.Count > 0 but found 0"

**Impact:** All SyntheticEventPipelineE2ETests assertions fail because data written by broadcaster isn't visible to test assertions

---

### Issue 3: HttpClient Timeout Race Conditions
**File:** `src/TrueCommerce.Api/Application/Broadcasting/EventBroadcaster.cs`  
**Root Cause:** Mock HTTP handler setup doesn't properly coordinate with async event broadcasting

**Evidence:**
- Lines 228-256: `CallTriageEndpointAsync()` makes real HTTP call via `_httpClientFactory.CreateClient("TrueCommerceApi")`
- Lines 238-239: Calls `/events/triage` endpoint
- Test setup in `SyntheticEventPipelineE2ETests` mocks factory AFTER broadcaster is created
- Line 43-47: Broadcaster created with mock factory, but factory setup happens later

**The Problem:**
```csharp
// Constructor gets mock factory
_broadcaster = new EventBroadcaster(
    _scopeFactory,
    _catalog,
    _logStream,
    _mockHttpClientFactory.Object);  // Mock setup may not be complete

// Later in test:
await SetupTriageHttpMock();  // THIS RUNS AFTER BROADCASTER STARTS
await _broadcaster.StartAsync(cts.Token);  // Race condition!
```

**Failure Mode:**
- First call to HTTP endpoint finds no mock setup
- `HttpRequestException: Connection refused` on localhost:5000
- Broadcaster retries but timing issues cause timeouts

**Impact:** Broadcast tests intermittently fail due to timing dependencies

---

### Issue 4: Async Coordination Race Conditions in Workflow
**File:** `src/TrueCommerce.Api/Application/Broadcasting/EventBroadcaster.cs`  
**Root Cause:** StopAsync() doesn't properly wait for in-flight operations

**Evidence:**
- Line 82-103: `StopAsync()` implementation
- Line 88: `_cancellationTokenSource?.Cancel()` fires cancellation
- Line 90-100: Waits for broadcast task, but doesn't coordinate database operations
- Line 177: `SaveTriagedEventAsync()` creates NEW scope - may race with StopAsync

**The Problem:**
```csharp
// Test code:
await _broadcaster.StartAsync(cts.Token);
await Task.Delay(2000, cts.Token);  // Wait for processing
await _broadcaster.StopAsync();      // Cancel broadcast loop

// But SaveTriagedEventAsync may be in-flight:
// - CreateScope() returns scope
// - SaveChanges() queued but not yet completed
// - StopAsync() cancels token while SaveChanges() executing
```

**Failure Mode:**
- SaveTriagedEventAsync() throws OperationCanceledException
- Data not persisted
- Test reads empty database: "Expected count > 0 but found 0"

**Impact:** Async operations don't complete, data loss, assertion failures

---

### Issue 5: Test Fixture Pattern Inconsistency
**Problem:** Tests are split between two patterns:
1. **Correct Pattern** (OperationalControllerIntegrationTests, EndpointIntegrationTests):
   - Uses TestWebApplicationFactory
   - Creates isolated HttpClient per test
   - Proper dependency injection setup

2. **Wrong Pattern** (E2EWorkflowTests, SyntheticEventPipelineE2ETests):
   - Hardcoded localhost:5000
   - Static HttpClient shared across tests
   - Manual mock setup without DI

**Impact:** No consistency, maintenance burden, test failures across the suite

---

## Summary Table

| Issue | Severity | File | Impact |
|-------|----------|------|--------|
| Localhost:5000 dependency | CRITICAL | E2EWorkflowTests.cs | All E2E tests fail without running API |
| DbContext isolation | CRITICAL | SyntheticEventPipelineE2ETests.cs | Data visibility failures, empty assertions |
| HTTP mock race condition | HIGH | EventBroadcaster.cs + tests | Intermittent timeout failures |
| Async coordination | HIGH | EventBroadcaster.cs | Data loss, race conditions |
| Test pattern inconsistency | MEDIUM | Multiple | Maintenance burden, confusion |

---

## Recommended Fixes

### Fix 1: Refactor E2EWorkflowTests to use TestWebApplicationFactory
- Replace static HttpClient with factory-created client
- Add database reset/isolation per test
- Remove localhost:5000 hardcoding

### Fix 2: Fix DbContext Isolation in SyntheticEventPipelineE2ETests
- Share a single in-memory database across all scopes
- Use same DbContextOptions instance
- Ensure broadcaster and test read/write to same store

### Fix 3: Implement Proper HTTP Mock Coordination
- Set up all mocks BEFORE starting broadcaster
- Use dependency injection for HttpClientFactory
- Add comprehensive error handling

### Fix 4: Improve Async Coordination
- Add graceful shutdown timeout
- Ensure all in-flight operations complete before assertions
- Add database flush between setup and assertions

### Fix 5: Establish Consistent Test Pattern
- All integration tests use TestWebApplicationFactory
- Remove all localhost hardcoding
- Standardize per-test cleanup
