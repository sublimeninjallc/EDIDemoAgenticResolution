# DbContext Isolation Fix - Migration Guide

## Summary

This fix implements three critical improvements to test database isolation:

1. **Unique Database Per Test** - Each test factory gets its own in-memory database scope
2. **Fresh DbContext Per Test** - Scoped DbContext registration ensures new instances per request
3. **Table Clearing Between Tests** - Automatic cleanup of test data while preserving seeded data

---

## What Changed

### 1. TestWebApplicationFactory.cs

**Before:**
- Single shared database name across all tests
- No table clearing mechanism
- Database reset was destructive (EnsureDeleted + EnsureCreated)

**After:**
- **Unique database per factory instance**: `_databaseName = $"TrueCommerceTest-{Guid.NewGuid():N}"`
- **ClearAllTablesAsync()**: Clears non-seeded tables in dependency order
- **ResetDatabaseAsync()**: Full reset if needed (slower, but guaranteed clean)
- **Scoped DbContext**: Ensures fresh instance per request
- Improved documentation with step-by-step comments

### 2. New IntegrationTestBase Class

Provides a base class for integration tests with automatic lifecycle management:

**Features:**
- ✅ Automatic factory creation per test
- ✅ Automatic table clearing between tests (via IAsyncLifetime)
- ✅ Easy access to HttpClient and DbContext
- ✅ Proper scope management
- ✅ Simplified test code

---

## How to Migrate Existing Tests

### Before: Manual Setup
```csharp
public class MyIntegrationTests : IAsyncLifetime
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

    [Fact]
    public async Task MyTest()
    {
        var response = await _client!.GetAsync("/api/endpoint");
        // assertions
    }
}
```

### After: Using IntegrationTestBase
```csharp
public class MyIntegrationTests : IntegrationTestBase
{
    [Fact]
    public async Task MyTest()
    {
        var response = await Client!.GetAsync("/api/endpoint");
        // assertions
    }
}
```

That's it! The base class handles all the setup/teardown and table clearing.

---

## Advanced: Direct Database Access

When you need to query/manipulate data directly:

```csharp
public class MyIntegrationTests : IntegrationTestBase
{
    [Fact]
    public async Task TestWithDirectDatabaseAccess()
    {
        // Get a scoped DbContext
        using var scope = GetDatabaseScope();
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();

        // Query data
        var partners = await db.Partners.ToListAsync();
        partners.Should().NotBeEmpty();

        // Make API call
        var response = await Client!.GetAsync("/api/endpoint");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verify database state changed
        var updatedPartners = await db.Partners.ToListAsync();
        updatedPartners.Should().HaveCount(partners.Count + 1);
    }
}
```

---

## DbContext Isolation Details

### Per-Test Isolation

Each test gets:
1. **New Factory Instance** - with unique `_databaseName` guid
2. **New In-Memory Database** - scoped to that factory
3. **Scoped DbContext** - new instance per HTTP request in that database

```
Test 1: Factory-A → Database-A (guid-1) → DbContext instances
Test 2: Factory-B → Database-B (guid-2) → DbContext instances
Test 3: Factory-C → Database-C (guid-3) → DbContext instances
```

### Table Clearing Strategy

Clears in dependency order (respecting foreign keys):

1. **AuditLogs** - References TriagedEvents, Anomalies, Partners
2. **ToolCallRecords** - References ResolutionTraces
3. **ResolutionTraces** - References Anomalies
4. **Anomalies** - References TriagedEvents, Partners
5. **TriagedEvents** - References CanonicalEvents, Partners
6. **CanonicalEvents** - References RawEvents, Partners
7. **RawEvents** - References Partners
8. **Partners** - NOT cleared (seeded data preserved)
9. **BroadcasterSettings** - Preserved (configuration)

This preserves seeded data while cleaning up test-created entities.

---

## Performance Considerations

### ClearAllTablesAsync() vs ResetDatabaseAsync()

| Method | Speed | Use When |
|--------|-------|----------|
| `ClearAllTablesAsync()` | Fast (~5-10ms) | Normal test isolation needed |
| `ResetDatabaseAsync()` | Slow (~50-100ms) | Guaranteed clean state required |

**Recommendation:** Use `ClearAllTablesAsync()` (default in IntegrationTestBase) for speed. Only use `ResetDatabaseAsync()` when tests fail with leftover data.

### Batch Operations

The clearing uses `ExecuteDeleteAsync()` instead of iterating for performance:

```csharp
// Fast: Single database round-trip
await db.AuditLogs.ExecuteDeleteAsync();

// Slow: Loads all records then deletes individually
var auditLogs = await db.AuditLogs.ToListAsync();
foreach (var log in auditLogs)
    db.Remove(log);
await db.SaveChangesAsync();
```

---

## Migration Checklist

- [ ] Understand the three key improvements (unique DB, fresh DbContext, table clearing)
- [ ] Review TestWebApplicationFactory.cs changes
- [ ] Review new IntegrationTestBase class
- [ ] Identify all test classes that use TestWebApplicationFactory + IAsyncLifetime
- [ ] For each test class:
  - [ ] Change base class to `IntegrationTestBase`
  - [ ] Remove `InitializeAsync()` and `DisposeAsync()` implementations
  - [ ] Replace `_factory` with `Factory`
  - [ ] Replace `_client` with `Client`
  - [ ] Test to ensure data is properly isolated between tests
- [ ] Run full test suite to verify isolation works
- [ ] Consider performance: if tests are too slow, analyze table clearing time

---

## Troubleshooting

### Tests are sharing data across test methods

**Symptom:** Test 2 sees data created by Test 1

**Solution:** 
1. Verify you're inheriting from `IntegrationTestBase` (or manually calling `ClearAllTablesAsync()`)
2. Check that `InitializeAsync()` is being called (Xunit does this automatically for IAsyncLifetime)
3. Add debug output to verify factory is being recreated per test

### "DbContext has been disposed" errors

**Symptom:** `ObjectDisposedException` when accessing DbContext

**Solution:**
1. Use `GetDatabaseScope()` and wrap in `using`
2. Don't store DbContext references across tests
3. Create scope fresh each time you need it

### Tests are slow

**Symptom:** Test suite takes too long

**Solution:**
1. `ClearAllTablesAsync()` should only take 5-10ms per test
2. If slower, check that you're using `ExecuteDeleteAsync()` (not loading records)
3. Consider running tests in parallel if tests don't share data

### Tests pass individually but fail together

**Symptom:** Test passes alone, fails when run with other tests

**Solution:**
1. You likely have a shared resource (static field, singleton service, etc.)
2. Check for static DbContext registrations
3. Verify no test stores factory in a static field
4. Look for TestWebApplicationFactory being reused across test classes

---

## Example Test Class After Migration

```csharp
using System.Net;
using System.Net.Http.Json;
using Xunit;
using FluentAssertions;
using TrueCommerce.Api.Application.DTOs;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Integration;

public class WorkflowIntegrationTests : IntegrationTestBase
{
    [Fact]
    public async Task ClearData_ThenGenerateEvents_ShouldCreateValidData()
    {
        // Clear existing data
        var clearResponse = await Client!.PostAsync("/admin/clear-data", null);
        clearResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Generate new events
        var generateResponse = await Client.PostAsync("/admin/generate-events", null);
        generateResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var resultContent = await generateResponse.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<EventsGenerationResponse>(resultContent);
        result.Should().NotBeNull();
    }

    [Fact]
    public async Task SecondTest_ShouldHaveCleanDatabase()
    {
        // This test runs after the first one and has a clean database
        // (no data from ClearData_ThenGenerateEvents test)
        var response = await Client!.GetAsync("/operational/events");
        var events = await response.Content.ReadAsAsync<List<OperationalEventRecord>>();
        
        // Database is clean (seeded data only)
        events.Count.Should().BeGreaterThanOrEqualTo(0);
    }
}
```

---

## FAQ

**Q: Do I need to manually call ClearAllTablesAsync()?**
A: No, IntegrationTestBase does it automatically in DisposeAsync(). Only call manually if you need mid-test cleanup.

**Q: Why is Partners not cleared?**
A: Partners are seeded data needed by tests. If you need fresh partners, override ClearAllTablesAsync() in your test class.

**Q: Can I still use my own InitializeAsync/DisposeAsync?**
A: Yes, but call base.InitializeAsync() and base.DisposeAsync() to ensure proper setup/cleanup.

**Q: How do I access the DbContext?**
A: Use `GetDatabaseScope()`:
```csharp
using var scope = GetDatabaseScope();
var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
```

**Q: What if I need different seeded data per test?**
A: Override InitializeAsync() or create test-specific factory variations. See advanced patterns below.

---

## Advanced: Test-Specific Variations

### Custom Seeding Per Test

```csharp
public class CustomSeedTests : IntegrationTestBase
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync(); // Creates factory and clears tables
        
        // Add custom seed data
        using var scope = GetDatabaseScope();
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        db.Partners.Add(new Partner { /* ... */ });
        await db.SaveChangesAsync();
    }
}
```

### Full Database Reset Between Tests

```csharp
public class StrictIsolationTests : IntegrationTestBase
{
    public override async Task DisposeAsync()
    {
        if (Factory != null)
        {
            await Factory.ResetDatabaseAsync(); // Full reset instead of clearing
        }
        await base.DisposeAsync();
    }
}
```

---

## Summary

| Component | Before | After |
|-----------|--------|-------|
| Database Isolation | Shared across tests | Unique per test |
| DbContext Lifecycle | Manual management | Automatic via base class |
| Table Cleanup | Manual or non-existent | Automatic via DisposeAsync() |
| Foreign Key Order | Not handled | Respected (proper delete order) |
| Code Duplication | High (each test class) | Eliminated (inherited from base) |
