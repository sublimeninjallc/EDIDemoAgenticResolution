# DbContext Isolation - Quick Reference

## TL;DR

- **Use `IntegrationTestBase`** as your test class base class
- **Each test gets a unique database** (isolated via factory guid)
- **Tables are auto-cleared between tests** (no manual cleanup needed)
- **Call `GetDatabaseScope()` if you need direct DB access**

---

## Basic Test Template

```csharp
using Xunit;
using FluentAssertions;
using TrueCommerce.Api.Tests.Infrastructure;

namespace TrueCommerce.Api.Tests.Integration;

public class MyIntegrationTests : IntegrationTestBase
{
    [Fact]
    public async Task MyTest_ShouldDoSomething()
    {
        // Arrange
        var request = new MyRequest { /* ... */ };

        // Act
        var response = await Client!.PostAsJsonAsync("/api/endpoint", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```

That's it. No setup, no cleanup, no factories.

---

## Common Patterns

### Make HTTP Request
```csharp
var response = await Client!.GetAsync("/api/endpoint");
var data = await response.Content.ReadAsAsync<MyDto>();
```

### Make POST Request
```csharp
var response = await Client!.PostAsJsonAsync("/api/endpoint", myData);
response.StatusCode.Should().Be(HttpStatusCode.OK);
```

### Query Database Directly
```csharp
using var scope = GetDatabaseScope();
var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
var items = await db.SomeEntity.ToListAsync();
```

### Verify API Call Changed Database
```csharp
[Fact]
public async Task CreateEvent_ShouldAddToDatabase()
{
    // Get initial count
    using var scope1 = GetDatabaseScope();
    var db1 = scope1.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    var beforeCount = await db1.Events.CountAsync();

    // Make API call
    var response = await Client!.PostAsJsonAsync("/events", eventData);
    response.StatusCode.Should().Be(HttpStatusCode.OK);

    // Get new count
    using var scope2 = GetDatabaseScope();
    var db2 = scope2.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    var afterCount = await db2.Events.CountAsync();

    afterCount.Should().Be(beforeCount + 1);
}
```

---

## Inherited Properties

| Property | Type | Use For |
|----------|------|---------|
| `Client` | `HttpClient?` | Making HTTP requests |
| `Factory` | `TestWebApplicationFactory?` | Advanced scenarios only |

### Example
```csharp
[Fact]
public async Task MyTest()
{
    var response = await Client!.GetAsync("/api/data");
    // ✅ Use Client directly
}
```

---

## Inherited Methods

| Method | Returns | Use For |
|--------|---------|---------|
| `GetDatabaseScope()` | `IServiceScope` | Direct database access |

### Example
```csharp
using var scope = GetDatabaseScope();
var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
var data = await db.MyEntity.ToListAsync();
```

---

## Factory Methods (For Advanced Use)

If you need to use the factory directly:

```csharp
// Clear all tables manually (normally auto-done)
await Factory!.ClearAllTablesAsync();

// Reset entire database (slower, but complete reset)
await Factory!.ResetDatabaseAsync();

// Get a new scope for database access (same as GetDatabaseScope())
using var scope = Factory!.CreateDatabaseScope();
```

---

## What Gets Cleared Between Tests?

**Cleared:**
- AuditLogs
- ToolCallRecords
- ResolutionTraces
- Anomalies
- TriagedEvents
- CanonicalEvents
- RawEvents

**NOT Cleared (Seeded Data Preserved):**
- Partners
- BroadcasterSettings

This means seeded partners (Walmart, Amazon) are always available in every test.

---

## Seeded Data Available in Every Test

```csharp
[Fact]
public async Task AllTests_HaveAccessToSeededPartners()
{
    using var scope = GetDatabaseScope();
    var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    
    var walmart = await db.Partners
        .FirstAsync(p => p.PartnerName == "Walmart");
    
    walmart.Should().NotBeNull();
    walmart.Id.Should().Be(Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"));
}
```

---

## Troubleshooting

### Tests Share Data
**Problem:** Test 2 sees data from Test 1

**Fix:** Make sure you inherit from `IntegrationTestBase` (not `IAsyncLifetime`)

```csharp
// ❌ Wrong
public class MyTests : IAsyncLifetime { }

// ✅ Right
public class MyTests : IntegrationTestBase { }
```

### DbContext Disposed Error
**Problem:** `ObjectDisposedException: DbContext has been disposed`

**Fix:** Use `using` with `GetDatabaseScope()`

```csharp
// ❌ Wrong
var scope = GetDatabaseScope();
var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
var data = await db.MyEntity.ToListAsync();
// scope not disposed

// ✅ Right
using var scope = GetDatabaseScope();
var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
var data = await db.MyEntity.ToListAsync();
```

### Client is Null
**Problem:** `NullReferenceException: Object reference not set to an instance`

**Fix:** Use null-coalescing operator or check InitializeAsync ran

```csharp
// ✅ Right - null-coalescing operator
var response = await Client!.GetAsync("/api/data");

// Or check explicitly
if (Client != null)
{
    var response = await Client.GetAsync("/api/data");
}
```

### Different Results in Different Test Order
**Problem:** Tests pass individually, fail when run together

**Possible causes:**
1. Not using IntegrationTestBase (shared database)
2. Static fields storing factory or data
3. Using seeded data that shouldn't be assumed

**Fix:**
1. Verify inheritance from IntegrationTestBase
2. Remove any static fields from test class
3. Be explicit about seeded data assumptions

---

## Migration from IAsyncLifetime

If your test currently looks like this:

```csharp
public class MyTests : IAsyncLifetime
{
    private TestWebApplicationFactory? _factory;
    private HttpClient? _client;

    public async Task InitializeAsync() { /* setup */ }
    public async Task DisposeAsync() { /* cleanup */ }

    [Fact]
    public async Task MyTest() { await _client!.GetAsync("..."); }
}
```

Change it to this:

```csharp
public class MyTests : IntegrationTestBase
{
    [Fact]
    public async Task MyTest() { await Client!.GetAsync("..."); }
}
```

That's it. Everything else is automatic.

---

## File Organization

```
tests/TrueCommerce.Api.Tests/
├── Infrastructure/
│   ├── TestWebApplicationFactory.cs      ← Core factory with isolation
│   ├── IntegrationTestBase.cs            ← Base class for all integration tests
│   ├── MIGRATION_GUIDE.md                ← Detailed migration instructions
│   ├── EXAMPLE_MIGRATION.md              ← Before/after examples
│   ├── TECHNICAL_DETAILS.md              ← Architecture & deep dive
│   └── QUICK_REFERENCE.md                ← This file
├── Integration/
│   ├── DataConsistencyTests.cs           ← Inherit from IntegrationTestBase
│   ├── WorkflowIntegrationTests.cs       ← Inherit from IntegrationTestBase
│   └── ...
└── ...
```

---

## Performance

- **Per-test cleanup:** ~5-10ms (using ExecuteDeleteAsync)
- **Full database reset:** ~50-100ms (using ResetDatabaseAsync)
- **Test isolation:** Automatic, no performance cost

**Recommendation:** Cleanup is fast enough for even large test suites. Don't worry about performance impact.

---

## One-Liners

```csharp
// Get HttpClient
var response = await Client!.GetAsync("/api/data");

// Get Database
using var scope = GetDatabaseScope();
var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();

// Query Database
var items = await db.MyEntity.ToListAsync();

// Add to Database
db.MyEntity.Add(newItem);
await db.SaveChangesAsync();

// Test HTTP + Database
var beforeCount = await db.MyEntity.CountAsync();
await Client!.PostAsJsonAsync("/api/data", item);
var afterCount = await db.MyEntity.CountAsync();
afterCount.Should().Be(beforeCount + 1);
```

---

## Checklist: I'm Starting a New Integration Test

- [ ] Class inherits from `IntegrationTestBase`
- [ ] Use `Client!` for HTTP requests
- [ ] Use `GetDatabaseScope()` for direct DB access
- [ ] Wrap GetDatabaseScope in `using`
- [ ] Expected seeded data: Partners (Walmart, Amazon)
- [ ] Each test gets clean database
- [ ] No manual setup/cleanup needed

---

## Checklist: I'm Migrating an Existing Test

- [ ] Change `IAsyncLifetime` to `IntegrationTestBase`
- [ ] Delete `InitializeAsync()` method
- [ ] Delete `DisposeAsync()` method
- [ ] Remove `_factory` field
- [ ] Remove `_client` field
- [ ] Replace `_factory` with `Factory`
- [ ] Replace `_client!.` with `Client!.`
- [ ] Run tests individually (should pass)
- [ ] Run tests together (should pass)
- [ ] Run tests in different order (should pass)

---

## Advanced: Custom Database State Per Test

If you need special seeded data for a specific test:

```csharp
public class SpecialDataTests : IntegrationTestBase
{
    [Fact]
    public async Task TestWithCustomData()
    {
        // Add custom data after factory init
        using var scope = GetDatabaseScope();
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        
        db.MyEntity.Add(new MyEntity { /* custom data */ });
        await db.SaveChangesAsync();

        // Now make API calls that depend on this data
        var response = await Client!.GetAsync("/api/endpoint");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```

---

## Advanced: Override Cleanup Behavior

```csharp
public class StrictCleanupTests : IntegrationTestBase
{
    public override async Task DisposeAsync()
    {
        // Use full reset instead of clearing tables
        if (Factory != null)
        {
            await Factory.ResetDatabaseAsync();
        }
        await base.DisposeAsync();
    }
}
```

---

## See Also

- **MIGRATION_GUIDE.md** - Detailed step-by-step migration
- **EXAMPLE_MIGRATION.md** - Before/after code examples
- **TECHNICAL_DETAILS.md** - How it works under the hood

---

## Questions?

- How do I run tests? `dotnet test`
- How do I debug a test? Set breakpoint, run with debugger
- How do I skip a test? Add `[Fact(Skip = "reason")]`
- How do I run one test? `dotnet test --filter TestClassName.TestMethodName`

---

Last Updated: 2026-07-15
