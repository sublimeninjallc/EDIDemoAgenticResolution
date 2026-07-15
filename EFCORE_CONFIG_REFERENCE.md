# Entity Framework Core Configuration Changes - Quick Reference

## 1. Entity Configuration (Entities.cs)

### Before
```csharp
public abstract class AuditedEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
```

### After
```csharp
using System.ComponentModel.DataAnnotations;

public abstract class AuditedEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
```

## 2. DbContext Configuration (TrueCommerceDbContext.cs)

### Before
```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);

    modelBuilder.Entity<TriagedEvent>()
        .Property(entity => entity.Confidence)
        .HasPrecision(18, 4);

    // ... rest of configuration
}
```

### After
```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);

    // ============================================================================
    // OPTIMISTIC CONCURRENCY CONFIGURATION
    // ============================================================================
    ConfigureConcurrency<Partner>(modelBuilder);
    ConfigureConcurrency<RawEvent>(modelBuilder);
    ConfigureConcurrency<CanonicalEvent>(modelBuilder);
    ConfigureConcurrency<TriagedEvent>(modelBuilder);
    ConfigureConcurrency<Anomaly>(modelBuilder);
    ConfigureConcurrency<ResolutionTrace>(modelBuilder);
    ConfigureConcurrency<ToolCallRecord>(modelBuilder);
    ConfigureConcurrency<BroadcasterSettings>(modelBuilder);
    ConfigureConcurrency<AuditLog>(modelBuilder);

    modelBuilder.Entity<TriagedEvent>()
        .Property(entity => entity.Confidence)
        .HasPrecision(18, 4);

    // ... rest of configuration
}

// Add this helper method at the end of the class
private static void ConfigureConcurrency<TEntity>(ModelBuilder modelBuilder)
    where TEntity : AuditedEntity
{
    modelBuilder.Entity<TEntity>()
        .Property(e => e.RowVersion)
        .IsRowVersion();
}
```

## 3. Transaction Extension (New File)

Create `/Infrastructure/DbContextTransactionExtensions.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace TrueCommerce.Api.Infrastructure;

public static class DbContextTransactionExtensions
{
    /// <summary>
    /// Executes an operation within a transaction with automatic rollback on exception.
    /// </summary>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this TrueCommerceDbContext dbContext,
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteInTransactionAsync(
            dbContext,
            operation,
            System.Data.IsolationLevel.ReadCommitted,
            cancellationToken);
    }

    /// <summary>
    /// Executes an operation within a transaction with specified isolation level.
    /// </summary>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this TrueCommerceDbContext dbContext,
        Func<Task<T>> operation,
        System.Data.IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        IDbContextTransaction? transaction = null;
        try
        {
            transaction = await dbContext.Database.BeginTransactionAsync(
                isolationLevel, 
                cancellationToken);
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry.",
                ex);
        }
        catch (Exception ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                $"An error occurred during transaction execution: {ex.Message}",
                ex);
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Executes an operation without returning a value.
    /// </summary>
    public static async Task ExecuteInTransactionAsync(
        this TrueCommerceDbContext dbContext,
        Func<Task> operation,
        CancellationToken cancellationToken = default)
    {
        await ExecuteInTransactionAsync(
            dbContext,
            operation,
            System.Data.IsolationLevel.ReadCommitted,
            cancellationToken);
    }

    /// <summary>
    /// Executes an operation without return value with specified isolation level.
    /// </summary>
    public static async Task ExecuteInTransactionAsync(
        this TrueCommerceDbContext dbContext,
        Func<Task> operation,
        System.Data.IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        IDbContextTransaction? transaction = null;
        try
        {
            transaction = await dbContext.Database.BeginTransactionAsync(
                isolationLevel, 
                cancellationToken);
            await operation();
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry.",
                ex);
        }
        catch (Exception ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                $"An error occurred during transaction execution: {ex.Message}",
                ex);
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }
}
```

## 4. Service Usage Pattern

### Before (EventsTriageService)
```csharp
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        () => dbContext.SaveChangesAsync(cancellationToken),
        "SaveTriagedEvent",
        cancellationToken),
    "SaveTriagedEvent",
    "TriagedEvent");
```

### After (EventsTriageService)
```csharp
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        async () => await dbContext.ExecuteInTransactionAsync(
            async () => await dbContext.SaveChangesAsync(cancellationToken),
            System.Data.IsolationLevel.ReadCommitted,
            cancellationToken),
        "SaveTriagedEventWithTransaction",
        cancellationToken),
    "SaveTriagedEventWithTransaction",
    "TriagedEvent");
```

### Before (AnomalyResolutionService)
```csharp
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        () => dbContext.SaveChangesAsync(cancellationToken),
        "SaveResolutionTrace",
        cancellationToken),
    "SaveResolutionTrace",
    "ResolutionTrace");
```

### After (AnomalyResolutionService)
```csharp
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        async () => await dbContext.ExecuteInTransactionAsync(
            async () => await dbContext.SaveChangesAsync(cancellationToken),
            System.Data.IsolationLevel.ReadCommitted,
            cancellationToken),
        "SaveResolutionTraceWithTransaction",
        cancellationToken),
    "SaveResolutionTraceWithTransaction",
    "ResolutionTrace");
```

## 5. Migration Commands

### Create Migration
```bash
cd src/TrueCommerce.Api
dotnet ef migrations add AddRowVersionConcurrencyTokens
```

### Expected SQL (SQL Server)
```sql
/* Add RowVersion column to all 9 tables */
ALTER TABLE [Partners] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [RawEvents] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [CanonicalEvents] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [TriagedEvents] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [Anomalies] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [ResolutionTraces] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [ToolCallRecords] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [BroadcasterSettings] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [AuditLogs] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
```

### Apply Migration
```bash
dotnet ef database update
```

## 6. Configuration Comparison Table

| Aspect | Before | After |
|--------|--------|-------|
| **Concurrency Control** | None | Optimistic with RowVersion |
| **Transaction Management** | SaveChangesAsync only | BeginTransaction + ExecuteInTransactionAsync |
| **Isolation Level** | Default | Configurable (ReadCommitted) |
| **Exception Handling** | Basic | Concurrency + Rollback detection |
| **Atomicity** | Per entity | Per operation |
| **Retry Support** | Via RetryPolicy | Via RetryPolicy |

## 7. EF Core Data Annotations Used

### [Timestamp]
```csharp
[Timestamp]
public byte[]? RowVersion { get; set; }
```

**What it does**:
- Marks property as optimistic concurrency token
- Maps to ROWVERSION in SQL Server
- Maps to xmin in PostgreSQL
- Automatically updated by database on each change
- Included in WHERE clause during updates

**Why**:
- Prevents lost updates when concurrent requests modify same entity
- Automatic versioning without application logic
- Minimal performance overhead

## 8. Fluent API Configuration (Alternative)

Instead of `[Timestamp]` attribute, could use fluent API:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Partner>()
        .Property(e => e.RowVersion)
        .IsRowVersion()
        .ValueGeneratedOnAddAndUpdate();

    // Repeat for each entity...
}
```

But using the `[Timestamp]` attribute with helper method is cleaner.

## 9. Checking Configuration

### Verify RowVersion is Configured
```csharp
// In test or setup code
var entityType = dbContext.Model.FindEntityType(typeof(Anomaly))
    ?? throw new InvalidOperationException("Entity not found");

var rowVersionProperty = entityType.FindProperty(nameof(AuditedEntity.RowVersion))
    ?? throw new InvalidOperationException("RowVersion property not configured");

var isConcurrencyToken = rowVersionProperty.IsConcurrencyToken;
var isRowVersion = rowVersionProperty.IsRowVersion;

Debug.WriteLine($"RowVersion configured: {isConcurrencyToken && isRowVersion}");
```

### View Generated SQL
```csharp
var sql = dbContext.Anomalies
    .Where(a => a.Id == anomalyId)
    .ToQueryString();

Console.WriteLine(sql);
// Shows: WHERE [a].[Id] = @__anomalyId_0 AND [a].[RowVersion] = @__p_0
```

## 10. Common Issues & Solutions

### Issue: "DbUpdateConcurrencyException when saving changes"
**Cause**: Entity was modified by another process
**Solution**: Catch and handle in calling code:
```csharp
try
{
    await dbContext.ExecuteInTransactionAsync(
        async () => await dbContext.SaveChangesAsync());
}
catch (InvalidOperationException ex) when (ex.Message.Contains("concurrency"))
{
    // Log, notify user, refresh data, retry
}
```

### Issue: "Multiple entities of type 'Anomaly' cannot be updated"
**Cause**: Same entity tracked in multiple contexts
**Solution**: Ensure one DbContext per operation:
```csharp
using var dbContext = new TrueCommerceDbContext(options);
// Do work
// Automatic disposal
```

### Issue: "Transaction timeout"
**Cause**: Long-running operations inside transaction
**Solution**: Move non-DB operations outside transaction:
```csharp
// Bad
await dbContext.ExecuteInTransactionAsync(async () =>
{
    await CallExternalApiAsync(); // BAD: blocking
    await dbContext.SaveChangesAsync();
});

// Good
await CallExternalApiAsync(); // Outside
await dbContext.ExecuteInTransactionAsync(
    async () => await dbContext.SaveChangesAsync());
```

## Summary of Changes

1. **Add RowVersion** to AuditedEntity
2. **Configure Concurrency** in OnModelCreating
3. **Create DbContextTransactionExtensions** helper
4. **Update Services** to use ExecuteInTransactionAsync
5. **Create & Apply Migration** to add columns

Total files changed: 5
Total lines added: ~250
Breaking changes: None (backward compatible)

