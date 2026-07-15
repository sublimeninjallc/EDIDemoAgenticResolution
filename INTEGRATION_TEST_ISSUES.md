# Integration Test Issues - Analysis After Port Fix

## Summary
After the port fix (5097 → 5000), the following issues remain in the integration test infrastructure:

---

## 1. DbContext State Leaking Between Tests

### Problem
- Each test class creates its own `TestWebApplicationFactory` instance with a unique in-memory database name (`_databaseName = $"TrueCommerceTest-{Guid.NewGuid():N}"`)
- While test isolation is good at the database level, **DbContext instances from earlier tests may still be cached in the service provider**
- The TestWebApplicationFactory uses `ServiceLifetime.Scoped` for DbContext, but the factory itself is reused within a test class

### Issues
1. **Change Tracking State**: EF Core change tracker can retain references to tracked entities across test methods within the same test class
2. **Query Cache**: LINQ query results cached in memory are not cleared between test methods
3. **Navigation Properties**: Lazy-loaded navigation properties from previous tests remain in memory

### File References
- `TestWebApplicationFactory.cs` (lines 37-41): DbContext registered as Scoped
- `EndpointIntegrationTests.cs` (lines 18-35): Single factory instance reused for all test methods

### Fix Strategy
Need to implement proper test isolation by:
1. Adding a `ResetDatabaseAsync()` call in test setup
2. Creating fresh factories per test method OR
3. Implementing IAsyncLifetime with database reset in DisposeAsync

---

## 2. HttpClient Connection Pooling Issues

### Problem
- Multiple test classes create their own HttpClient instances via `_factory.CreateClient()`
- The named HttpClient `"TrueCommerceApi"` in Program.cs (line 84-88) has a hardcoded BaseAddress: `http://localhost:5000`
- **EventBroadcaster uses CreateClient("TrueCommerceApi")** for making HTTP calls to itself

### Issues
1. **Port Mismatch in Production**: While tests use WebApplicationFactory (in-memory), production code references hardcoded port 5000
2. **Connection Pool Exhaustion**: Multiple concurrent test workers creating clients without disposal can exhaust the connection pool
3. **DNS Resolution Failures**: In-memory tests calling `localhost:5000` via HTTP client can fail if multiple concurrent tests compete for resources

### File References
- `Program.cs` (lines 84-88): Named HttpClient with hardcoded BaseAddress
- `EventBroadcaster.cs` (lines 234, 282): Uses `_httpClientFactory.CreateClient("TrueCommerceApi")`
- Multiple test classes creating `_factory.CreateClient()` without explicit `using` statement

### Fix Strategy
1. Make HttpClient BaseAddress configurable via IOptions pattern
2. Use environment-specific configuration for test vs production
3. Ensure all HttpClient instances are properly disposed
4. Consider using Polly for connection resilience

---

## 3. Test Data Not Cleaned Between Runs

### Problem
- The ResetDataService properly clears transactional data (lines 338-443 in ResetDataService.cs)
- **BUT: Each test class creates a different in-memory database, so data from previous test classes isn't cleared**
- Within a test class, seed data (Partners) is never cleaned, only transactional data

### Issues
1. **Partner Data Duplication**: When `SeedData.Initialize()` is called multiple times, Partners are re-seeded without clearing old ones
2. **Audit Log Accumulation**: Audit logs grow continuously across test methods within a class
3. **Test Order Dependency**: Tests may pass or fail depending on execution order if they rely on specific data counts

### File References
- `ResetDataService.cs` (lines 338-443): `ClearTransactionalDataAsync()` doesn't clear Partners
- `TestWebApplicationFactory.cs` (lines 54-63): `EnsureDatabaseCreatedAsync()` doesn't reset data
- `SeedData.cs`: Called at startup but never cleared between tests

### Fix Strategy
1. Modify `ResetDataService.ClearTransactionalDataAsync()` to also clear Partners if needed
2. Implement factory cleanup pattern: reset database after each test
3. Add explicit `await _factory.ResetDatabase()` in test cleanup

---

## 4. Factory Disposal and Resource Cleanup

### Problem
- WebApplicationFactory is expensive to create/destroy (creates new app instance each time)
- Current pattern: One factory per test class, disposed in `DisposeAsync()`
- **Issue**: Database might not be fully released before next test class starts

### Issues
1. **In-Memory Database Lock**: Multiple factories with different database names can cause contention
2. **Service Provider Not Fully Disposed**: The factory's services may not be released immediately
3. **File Handle Leaks**: If logging is writing to files, they might not be flushed before factory disposal

### File References
- `TestWebApplicationFactory.cs` (lines 13-77): Factory inherits from WebApplicationFactory
- `EndpointIntegrationTests.cs` (lines 30-35): `DisposeAsync()` disposes factory
- `Program.cs` (lines 173-189): Serilog configured with file rolling

### Fix Strategy
1. Implement explicit `Dispose()`/`DisposeAsync()` with try-finally
2. Force garbage collection between test classes (anti-pattern, but effective)
3. Use a factory pool for test classes that don't modify data

---

## 5. Configuration and Environment Issues

### Problem
- Tests use in-memory database but EventBroadcaster is configured for `localhost:5000` HTTP calls
- No mechanism to detect test environment vs production environment
- Logging configuration (Serilog) writes to disk during tests, causing file contention

### Issues
1. **No Test-Specific Appsettings**: Tests inherit production config
2. **Synthetic Event Pipeline**: EventBroadcaster attempts to call HTTP endpoints that don't exist in test context
3. **Log File Contention**: Multiple test workers writing to same log files

### File References
- `Program.cs` (lines 44-69): Appsettings configuration
- `EventBroadcaster.cs` (lines 149-213): HTTP calls to localhost:5000
- `Program.cs` (lines 173-189): Serilog file configuration

### Fix Strategy
1. Implement environment-aware configuration:
   ```csharp
   if (app.Environment.IsEnvironment("Test"))
   {
       // Use in-memory logging, disable HTTP calls
   }
   ```
2. Mock out EventBroadcaster in test configuration
3. Use test-specific log directory: Path.Combine(Path.GetTempPath(), $"logs-{Guid.NewGuid()}")

---

## Remaining Test Issues Found

### A. Concurrent Test Execution
- **File**: `ConcurrencyTests.cs`
- **Issue**: Tests create multiple concurrent HTTP requests but all use same factory
- **Risk**: Connection pool exhaustion with multiple test workers

### B. Performance Test Timeouts
- **File**: `PerformanceTests.cs`
- **Issue**: Performance thresholds may be violated when tests run concurrently
- **Risk**: Tests pass individually but fail in CI/CD

### C. E2E Workflow Tests
- **File**: `E2EWorkflowTests.cs`
- **Issue**: Tests create actual data via `/admin/reset-data` endpoint
- **Risk**: If test fails mid-workflow, data isn't cleaned up for next run

---

## Priority-Ranked Fixes

### HIGH PRIORITY (Breaking Tests)
1. **Implement proper DbContext reset between test methods** → Lines 68-76 in TestWebApplicationFactory.cs
2. **Add [Collection] attributes to prevent parallel execution** → All integration test classes
3. **Mock EventBroadcaster for test environment** → Program.cs configuration

### MEDIUM PRIORITY (Flakiness)
4. **Implement HttpClient pooling best practices** → Program.cs HttpClient setup
5. **Add test-specific configuration override** → TestWebApplicationFactory.ConfigureWebHost
6. **Clear seed data between test runs** → TestWebApplicationFactory

### LOW PRIORITY (Performance)
7. **Reduce logging verbosity in tests** → Program.cs Serilog setup
8. **Implement factory caching** → TestWebApplicationFactory base class
9. **Add test timeout enforcement** → Xunit collection definitions

---

## Recommended Implementation Order

1. **Phase 1 (Immediate)**
   - Add xUnit Collection attributes to prevent parallel execution
   - Implement `await _factory.ResetDatabase()` in all test DisposeAsync methods
   - Mock out EventBroadcaster in test environment

2. **Phase 2 (Week 1)**
   - Implement test-specific configuration in TestWebApplicationFactory
   - Add proper HttpClient disposal patterns
   - Implement IAsyncLifetime for factory cleanup

3. **Phase 3 (Week 2)**
   - Add connection pool management tests
   - Implement performance regression detection
   - Add smoke tests for test isolation

---

## Code Examples

### Fix #1: Add DbContext Reset
```csharp
// In TestWebApplicationFactory.ResetDatabase()
public async Task ResetDatabase()
{
    using (var scope = Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        try
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
            SeedData.Initialize(db);
        }
        catch (Exception ex)
        {
            // Log and continue
        }
    }
}
```

### Fix #2: Add xUnit Collection
```csharp
// Add to test class
[Collection("Integration Tests")]
public class EndpointIntegrationTests : IAsyncLifetime
{
    // ... existing code
}
```

### Fix #3: Environment-Aware Configuration
```csharp
// In Program.cs
if (builder.Environment.IsEnvironment("Test"))
{
    builder.Services.AddSingleton<IEventBroadcaster>(new MockEventBroadcaster());
}
else
{
    builder.Services.AddSingleton<IEventBroadcaster>(sp => new EventBroadcaster(...));
}
```

---

## Verification Steps

After implementing fixes, verify with:
```bash
# Run tests sequentially to test isolation
dotnet test --logger "console;verbosity=normal" --no-parallel

# Run tests with multiple workers to test concurrency safety
dotnet test --logger "console;verbosity=normal" --maxcpucount=4

# Run individual test classes to ensure factory cleanup
dotnet test --filter "ClassName=EndpointIntegrationTests"

# Monitor for connection exhaustion
# Use process monitor to check for open file handles
```
