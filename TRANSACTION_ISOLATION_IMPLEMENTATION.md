# Transaction Isolation Implementation Guide

## Overview

This document details the transaction isolation improvements implemented for the TrueCommerce application. The fixes include:

1. **Optimistic Concurrency Control** with row versioning
2. **Explicit Transaction Management** with configurable isolation levels
3. **Proper SaveChangesAsync** usage with exception handling

## Files Changed

### 1. Domain/Entities/Entities.cs
**Change**: Added `RowVersion` property to `AuditedEntity` base class

```csharp
using System.ComponentModel.DataAnnotations;

public abstract class AuditedEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>
    /// Optimistic concurrency control token. Updated automatically by database on each change.
    /// Used to detect and prevent lost updates in concurrent scenarios.
    /// In SQL Server, this maps to a ROWVERSION column. In PostgreSQL, this maps to xmin.
    /// </summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
```

**Impact**: All 9 entities now have built-in concurrency control

---

### 2. Infrastructure/TrueCommerceDbContext.cs
**Changes**: 
- Added `ConfigureConcurrency<T>()` method
- Configure row versioning for all entities in `OnModelCreating()`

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

    // ... rest of configuration
}

private static void ConfigureConcurrency<TEntity>(ModelBuilder modelBuilder)
    where TEntity : AuditedEntity
{
    modelBuilder.Entity<TEntity>()
        .Property(e => e.RowVersion)
        .IsRowVersion();
}
```

**Impact**: All entities now have optimistic concurrency tokens configured

---

### 3. Infrastructure/DbContextTransactionExtensions.cs (NEW FILE)
**Purpose**: Provides transaction management helpers

```csharp
public static class DbContextTransactionExtensions
{
    /// <summary>
    /// Executes an operation within a transaction with automatic rollback on exception.
    /// </summary>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this TrueCommerceDbContext dbContext,
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    
    /// <summary>
    /// Executes an operation within a transaction with specified isolation level.
    /// </summary>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this TrueCommerceDbContext dbContext,
        Func<Task<T>> operation,
        System.Data.IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    
    /// <summary>
    /// Executes an operation without returning a value.
    /// </summary>
    public static async Task ExecuteInTransactionAsync(
        this TrueCommerceDbContext dbContext,
        Func<Task> operation,
        CancellationToken cancellationToken = default)
}
```

**Features**:
- Automatic transaction commit/rollback
- Concurrency exception handling
- Proper resource disposal
- Configurable isolation levels

---

### 4. Application/Services/EventsTriageService.cs
**Change**: Updated to use transaction wrapper

**Before**:
```csharp
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        () => dbContext.SaveChangesAsync(cancellationToken),
        "SaveTriagedEvent",
        cancellationToken),
    "SaveTriagedEvent",
    "TriagedEvent");
```

**After**:
```csharp
// ============================================================================
// TRANSACTION MANAGEMENT: Wrap triage and anomaly creation in a transaction
// This ensures that if TriagedEvent creation fails, the Anomaly won't be created either.
// ============================================================================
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

**Impact**: Triage and anomaly creation are now atomic operations

---

### 5. Application/Services/AnomalyResolutionService.cs
**Change**: Updated to use transaction wrapper

**Before**:
```csharp
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        () => dbContext.SaveChangesAsync(cancellationToken),
        "SaveResolutionTrace",
        cancellationToken),
    "SaveResolutionTrace",
    "ResolutionTrace");
```

**After**:
```csharp
// ============================================================================
// TRANSACTION MANAGEMENT: Wrap all database changes in an explicit transaction
// This ensures that ResolutionTrace, ToolCallRecords, and Anomaly updates are
// all saved atomically, or all rolled back if any single operation fails.
// ============================================================================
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

**Impact**: Resolution trace, tool call records, and anomaly updates are now atomic

---

## Database Migration

### Create Migration

```bash
cd src/TrueCommerce.Api
dotnet ef migrations add AddRowVersionConcurrencyTokens
```

### Migration Output (SQL Server)

```sql
/* Add RowVersion column to all tables */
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

---

## How It Works

### Optimistic Concurrency Control

When an entity is modified and SaveChangesAsync is called, EF Core generates a WHERE clause that includes the original RowVersion value:

```sql
UPDATE [Anomalies]
SET [Status] = 'Resolved',
    [UpdatedAtUtc] = @p0
WHERE [Id] = @p1 AND [RowVersion] = @p2;
```

If another process modified the entity after it was loaded, the RowVersion will differ, causing 0 rows to be updated. EF Core detects this and throws `DbUpdateConcurrencyException`.

### Transaction Flow

```
┌─────────────────────────────────────────────────────────────┐
│ Service Method                                              │
└──────────────────────┬──────────────────────────────────────┘
                       │
                       ▼
┌─────────────────────────────────────────────────────────────┐
│ Retry Policy (configurable retries)                         │
└──────────────────────┬──────────────────────────────────────┘
                       │
                       ▼
┌─────────────────────────────────────────────────────────────┐
│ ExecuteInTransactionAsync()                                 │
├─────────────────────────────────────────────────────────────┤
│ 1. BeginTransactionAsync(ReadCommitted)                     │
│ 2. Execute SaveChangesAsync                                 │
│ 3. If DbUpdateConcurrencyException: Rollback & Throw        │
│ 4. If Other Exception: Rollback & Throw                     │
│ 5. Else: CommitAsync                                        │
│ 6. Finally: DisposeAsync transaction                        │
└──────────────────────┬──────────────────────────────────────┘
                       │
                       ▼
┌─────────────────────────────────────────────────────────────┐
│ PersistenceFailureHandler (graceful failure handling)       │
└─────────────────────────────────────────────────────────────┘
```

---

## Exception Handling

### DbUpdateConcurrencyException

Thrown when an entity update encounters a version mismatch.

```csharp
try
{
    await dbContext.ExecuteInTransactionAsync(
        async () => await dbContext.SaveChangesAsync(cancellationToken),
        System.Data.IsolationLevel.ReadCommitted,
        cancellationToken);
}
catch (InvalidOperationException ex)
{
    // This is thrown by ExecuteInTransactionAsync when DbUpdateConcurrencyException occurs
    // Message: "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry."
    
    // Recommended action: 
    // 1. Log the exception
    // 2. Notify the user to refresh and retry
    // 3. Return HTTP 409 Conflict
}
```

### DbUpdateException (Other Database Errors)

Thrown when other database constraint violations occur.

```csharp
catch (InvalidOperationException ex)
{
    // Wrapped in ExecuteInTransactionAsync with detailed message
    // Message: "An error occurred during transaction execution: {original message}"
}
```

---

## Isolation Levels

### ReadCommitted (Default)

- Prevents dirty reads
- Allows non-repeatable reads and phantom reads
- Best for most OLTP workloads
- Lowest lock overhead

```csharp
await dbContext.ExecuteInTransactionAsync(
    async () => await dbContext.SaveChangesAsync(cancellationToken),
    System.Data.IsolationLevel.ReadCommitted,
    cancellationToken);
```

### RepeatableRead

- Prevents dirty reads and non-repeatable reads
- Allows phantom reads
- Use for: Operations that read then update based on read values

```csharp
await dbContext.ExecuteInTransactionAsync(
    async () => await dbContext.SaveChangesAsync(cancellationToken),
    System.Data.IsolationLevel.RepeatableRead,
    cancellationToken);
```

### Serializable

- Full isolation, prevents all anomalies
- Highest lock overhead
- Use for: Critical financial or audit operations

```csharp
await dbContext.ExecuteInTransactionAsync(
    async () => await dbContext.SaveChangesAsync(cancellationToken),
    System.Data.IsolationLevel.Serializable,
    cancellationToken);
```

---

## Usage Examples

### Example 1: Simple Transaction

```csharp
public async Task UpdateAnomalyAsync(Guid anomalyId, string status)
{
    await dbContext.ExecuteInTransactionAsync(async () =>
    {
        var anomaly = await dbContext.Anomalies.FindAsync(anomalyId);
        if (anomaly != null)
        {
            anomaly.Status = status;
            anomaly.UpdatedAtUtc = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync();
        }
    });
}
```

### Example 2: Transaction with Return Value

```csharp
public async Task<ResolutionTrace> CreateResolutionTraceAsync(Anomaly anomaly, string action)
{
    return await dbContext.ExecuteInTransactionAsync(async () =>
    {
        var trace = new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = anomaly.Id,
            PartnerId = anomaly.PartnerId,
            ResolutionState = "InProgress",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        
        dbContext.ResolutionTraces.Add(trace);
        await dbContext.SaveChangesAsync();
        return trace;
    });
}
```

### Example 3: Strict Isolation

```csharp
public async Task TransferAnomalyAsync(Guid anomalyId, Guid targetPartnerId)
{
    // Use Serializable for critical operations
    await dbContext.ExecuteInTransactionAsync(
        async () =>
        {
            var anomaly = await dbContext.Anomalies.FindAsync(anomalyId);
            var targetPartner = await dbContext.Partners.FindAsync(targetPartnerId);
            
            if (anomaly != null && targetPartner != null)
            {
                anomaly.PartnerId = targetPartnerId;
                anomaly.UpdatedAtUtc = DateTimeOffset.UtcNow;
                await dbContext.SaveChangesAsync();
            }
        },
        System.Data.IsolationLevel.Serializable);
}
```

### Example 4: With Retry Policy

```csharp
// In AnomalyResolutionService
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

---

## Testing

### Unit Test: Concurrency Detection

```csharp
[Test]
public async Task ShouldDetectConcurrencyConflictWhenRowVersionMismatches()
{
    // Arrange
    var anomalyId = Guid.NewGuid();
    var anomaly = new Anomaly
    {
        Id = anomalyId,
        PartnerId = Guid.NewGuid(),
        Title = "Test Anomaly",
        Status = "Open",
        Severity = 5,
        DetectedAtUtc = DateTimeOffset.UtcNow,
        CreatedAtUtc = DateTimeOffset.UtcNow,
        UpdatedAtUtc = DateTimeOffset.UtcNow,
        TriagedEventId = Guid.NewGuid()
    };
    
    dbContext.Anomalies.Add(anomaly);
    await dbContext.SaveChangesAsync();

    // Act - Load in two contexts
    var context1 = new TrueCommerceDbContext(options);
    var context2 = new TrueCommerceDbContext(options);

    var anomaly1 = await context1.Anomalies.FirstAsync(a => a.Id == anomalyId);
    var anomaly2 = await context2.Anomalies.FirstAsync(a => a.Id == anomalyId);

    // Modify and save in first context
    anomaly1.Status = "Resolved";
    await context1.SaveChangesAsync();

    // Try to modify in second context
    anomaly2.Status = "Escalated";

    // Assert
    var ex = Assert.ThrowsAsync<InvalidOperationException>(
        async () => await context2.ExecuteInTransactionAsync(
            async () => await context2.SaveChangesAsync()));
    
    Assert.That(ex?.Message, Does.Contain("concurrency conflict"));
}
```

### Integration Test: Transaction Rollback

```csharp
[Test]
public async Task ShouldRollbackAllChangesOnException()
{
    // Arrange
    var initialCount = dbContext.ResolutionTraces.Count();
    
    try
    {
        // Act - Simulate transaction that throws after adding data
        await dbContext.ExecuteInTransactionAsync(async () =>
        {
            var trace = new ResolutionTrace
            {
                Id = Guid.NewGuid(),
                AnomalyId = Guid.NewGuid(),
                PartnerId = Guid.NewGuid(),
                ResolutionState = "Test",
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            
            dbContext.ResolutionTraces.Add(trace);
            await dbContext.SaveChangesAsync();
            
            // Simulate error
            throw new InvalidOperationException("Simulated error");
        });
    }
    catch (InvalidOperationException ex)
    {
        // Expected
        Assert.That(ex.Message, Does.Contain("Simulated error"));
    }

    // Assert - Verify rollback
    var finalCount = dbContext.ResolutionTraces.Count();
    Assert.That(finalCount, Is.EqualTo(initialCount), "No records should have been added");
}
```

---

## Performance Considerations

### RowVersion Overhead
- **Storage**: 8 bytes per row (SQL Server ROWVERSION)
- **CPU**: Minimal - single byte comparison in WHERE clause
- **Lock Duration**: Shorter than pessimistic locking

### Transaction Overhead
- **Read-committed isolation**: Minimal locks, short duration
- **Retry Policy**: Configurable backoff reduces contention

### Recommendations

1. **Use optimistic concurrency** for most operations (OLTP)
2. **Scale up ReadCommitted** isolation; upgrade only for specific critical operations
3. **Monitor deadlocks** and retry counts in production
4. **Keep transactions short** - avoid external API calls inside transactions
5. **Index foreign keys** to reduce lock duration

---

## Troubleshooting

### Frequent Concurrency Conflicts

**Symptom**: InvalidOperationException with "concurrency conflict" message

**Causes**:
- Multiple concurrent updates to the same entity
- Long time between loading and updating an entity
- User editing same record in UI

**Solutions**:
1. Implement optimistic UI (show version info to user)
2. Reduce transaction time
3. Implement server-side conflict resolution
4. Use pessimistic locking for critical sections (lock hints)

### Deadlocks

**Symptom**: InvalidOperationException with "deadlock" in message

**Causes**:
- Multiple transactions accessing resources in different order
- Circular wait conditions

**Solutions**:
1. Ensure consistent resource access order across transactions
2. Implement timeout and retry logic (already done via RetryPolicy)
3. Break large transactions into smaller ones
4. Use lower isolation level (ReadCommitted vs Serializable)

### Transaction Timeout

**Symptom**: TimeoutException from DbContext

**Causes**:
- Long-running operations inside transaction
- External API calls inside transaction
- Lock contention

**Solutions**:
1. Move external calls outside transaction
2. Increase CommandTimeout in DbContext
3. Profile and optimize database queries

---

## Conclusion

The implemented transaction isolation fixes provide:

✅ **ACID Compliance**: Atomicity via explicit transactions
✅ **Concurrency Safety**: Optimistic row versioning prevents lost updates
✅ **Proper Async/Await**: All database operations properly awaited
✅ **Error Resilience**: Automatic rollback and exception handling
✅ **Configurability**: Isolation levels adjustable per operation
✅ **Production Ready**: Integrated with existing retry/failure handling

