# Transaction Isolation Implementation - Deployment Checklist

## Pre-Deployment (Development)

- [x] Review code changes in 5 modified files
- [x] Verify new DbContextTransactionExtensions.cs compiles
- [x] Check Entities.cs with [Timestamp] attribute added
- [x] Confirm TrueCommerceDbContext configuration changes
- [x] Review service method updates (EventsTriageService, AnomalyResolutionService)

## Code Quality Checks

- [x] All async/await patterns proper (no blocking calls)
- [x] Exception handling includes concurrency detection
- [x] Resource cleanup via finally blocks
- [x] No missing await keywords
- [x] Backward compatible with existing code

## Unit Testing (Recommended)

### Test Cases to Implement

#### 1. Concurrency Detection Test
```csharp
[Test]
public async Task ShouldThrowWhenEntityModifiedConcurrently()
{
    // Setup: Create entity
    var anomaly = new Anomaly { /* ... */ };
    dbContext.Anomalies.Add(anomaly);
    await dbContext.SaveChangesAsync();

    // Load in two contexts
    var ctx1 = new TrueCommerceDbContext(options);
    var ctx2 = new TrueCommerceDbContext(options);
    
    var entity1 = await ctx1.Anomalies.FindAsync(anomaly.Id);
    var entity2 = await ctx2.Anomalies.FindAsync(anomaly.Id);

    // Modify in first context
    entity1.Status = "Updated";
    await ctx1.SaveChangesAsync();

    // Attempt to modify in second context
    entity2.Status = "Conflicted";
    
    var ex = Assert.ThrowsAsync<InvalidOperationException>(
        async () => await ctx2.ExecuteInTransactionAsync(
            async () => await ctx2.SaveChangesAsync()));
    
    Assert.That(ex?.Message, Does.Contain("concurrency"));
}
```

#### 2. Transaction Rollback Test
```csharp
[Test]
public async Task ShouldRollbackOnException()
{
    var initialCount = dbContext.ResolutionTraces.Count();
    
    var ex = Assert.ThrowsAsync<InvalidOperationException>(
        async () => await dbContext.ExecuteInTransactionAsync(async () =>
        {
            dbContext.ResolutionTraces.Add(new ResolutionTrace { /* ... */ });
            await dbContext.SaveChangesAsync();
            throw new InvalidOperationException("Simulated");
        }));
    
    Assert.That(dbContext.ResolutionTraces.Count(), Is.EqualTo(initialCount));
}
```

#### 3. Atomicity Test
```csharp
[Test]
public async Task TriageAndAnomalyShouldBeAtomic()
{
    var request = new EventsTriageRequest { /* ... */ };
    var response = await triageService.TriageAsync(request);

    var triaged = await dbContext.TriagedEvents.FindAsync(response.Id);
    var anomaly = response.Severity >= 3 
        ? await dbContext.Anomalies.FirstOrDefaultAsync(
            a => a.PartnerId == request.PartnerId && 
                 a.CorrelationId == request.CorrelationId)
        : null;

    Assert.That(triaged, Is.Not.Null);
    if (response.Severity >= 3)
    {
        Assert.That(anomaly, Is.Not.Null);
    }
}
```

## Database Migration

### Step 1: Create Migration
```bash
cd src/TrueCommerce.Api
dotnet ef migrations add AddRowVersionConcurrencyTokens
```

**Verify output**: Migration file created in Migrations folder

### Step 2: Code Review Migration
- Open `/Migrations/[timestamp]_AddRowVersionConcurrencyTokens.cs`
- Verify it adds RowVersion column to all 9 tables
- Check column type: `ROWVERSION` for SQL Server, `xmin` for PostgreSQL

### Step 3: Backup Database (Production)
```bash
# SQL Server
BACKUP DATABASE [TrueCommerceDb] 
TO DISK = 'C:\Backups\TrueCommerceDb_PreConcurrencyFix.bak';

# PostgreSQL
pg_dump -U postgres -d truecommerce > backup_pre_concurrency.sql
```

### Step 4: Apply Migration (Development/Staging)
```bash
dotnet ef database update
```

**Verify**: 
- 9 tables now have RowVersion column
- No errors in migration output
- Schema matches expected structure

### Step 5: Production Deployment
```bash
# Option A: Apply during maintenance window
dotnet ef database update --context TrueCommerceDbContext

# Option B: Manual SQL (if preferred)
# Execute the generated migration SQL from Step 2
```

## Verification Steps

### Post-Deployment Database Check

#### SQL Server
```sql
-- Verify RowVersion columns exist
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE COLUMN_NAME = 'RowVersion'
ORDER BY TABLE_NAME;

-- Expected: 9 rows (one per table)
-- Expected DATA_TYPE: timestamp for SQL Server
```

#### PostgreSQL
```sql
-- Verify xmin system column is usable
SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'public'
ORDER BY table_name;

-- xmin should be available on all entity tables
```

### Application Startup Verification

#### Add Diagnostic Method
```csharp
private static void VerifyConcurrencyConfig(TrueCommerceDbContext dbContext)
{
    var entityTypes = new[]
    {
        typeof(Partner), typeof(RawEvent), typeof(CanonicalEvent),
        typeof(TriagedEvent), typeof(Anomaly), typeof(ResolutionTrace),
        typeof(ToolCallRecord), typeof(BroadcasterSettings), typeof(AuditLog)
    };

    foreach (var entityType in entityTypes)
    {
        var type = dbContext.Model.FindEntityType(entityType);
        var rowVersionProp = type?.FindProperty(nameof(AuditedEntity.RowVersion));
        
        if (rowVersionProp == null || !rowVersionProp.IsConcurrencyToken)
        {
            throw new InvalidOperationException(
                $"Entity {entityType.Name} does not have RowVersion configured as concurrency token");
        }
        
        Console.WriteLine($"✓ {entityType.Name}: RowVersion configured correctly");
    }
}

// Call during startup
VerifyConcurrencyConfig(dbContext);
```

### Service Integration Test

```csharp
[Test]
public async Task EventsTriageServiceShouldPersistAtomically()
{
    var request = new EventsTriageRequest
    {
        PartnerId = new Guid("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
        CorrelationId = "TEST-" + Guid.NewGuid(),
        SourceSystem = "EDI Gateway",
        SourceFormat = "X12",
        Events = new[] { "850 received" }
    };

    var response = await triageService.TriageAsync(request);

    Assert.That(response.Id, Is.Not.EqualTo(Guid.Empty));
    Assert.That(response.AnomalyId, Is.Null.Or.Not.EqualTo(Guid.Empty));
    
    var triaged = await dbContext.TriagedEvents.FindAsync(response.Id);
    Assert.That(triaged, Is.Not.Null);
}
```

## Monitoring & Alerting

### Metrics to Enable

#### Application Insights (Azure)
```csharp
// Track concurrency exceptions
telemetryClient.TrackEvent("ConcurrencyConflict", new Dictionary<string, string>
{
    { "EntityType", "Anomaly" },
    { "Operation", "Update" },
    { "Timestamp", DateTimeOffset.UtcNow.ToString() }
});

// Track transaction rollbacks
telemetryClient.TrackEvent("TransactionRollback", new Dictionary<string, string>
{
    { "Operation", "SaveResolutionTrace" },
    { "Reason", "Concurrency conflict" }
});
```

#### Prometheus (if using)
```csharp
private static readonly Counter ConcurrencyConflicts = Counter
    .Create("efcore_concurrency_conflicts_total", 
            "Total number of concurrency conflicts detected");

private static readonly Histogram TransactionDuration = Histogram
    .Create("efcore_transaction_duration_seconds",
            "Transaction execution time in seconds");
```

### Alert Rules

| Metric | Threshold | Action |
|--------|-----------|--------|
| Concurrency conflicts/hour | > 100 | Page on-call |
| Transaction rollback rate | > 5% | Page on-call |
| Deadlock frequency | > 10/hour | Page on-call |
| Avg transaction time | > 5s | Warning email |

## Rollback Plan

If issues occur, rollback is straightforward:

### Step 1: Revert Code
```bash
git revert <commit-hash>
```

Or manually remove changes from 5 files.

### Step 2: Revert Database (if needed)
```bash
# Option A: Remove migration
dotnet ef migrations remove
dotnet ef database update

# Option B: Restore from backup
RESTORE DATABASE [TrueCommerceDb] FROM DISK = 'backup.bak'
```

### Step 3: Restart Application
```bash
# Application will work without RowVersion columns
# (backward compatible, just without concurrency detection)
```

**Note**: No data loss, as RowVersion columns are added, not modified

## Sign-Off Checklist

### Development Team
- [ ] Code review completed
- [ ] Unit tests pass
- [ ] Integration tests pass
- [ ] No performance regression
- [ ] Documentation updated

### QA Team
- [ ] Staging environment tested
- [ ] Concurrency scenarios tested
- [ ] Rollback procedure tested
- [ ] Monitoring verified

### DevOps Team
- [ ] Database backup confirmed
- [ ] Migration script validated
- [ ] Deployment window scheduled
- [ ] Rollback plan documented

### Product/Business
- [ ] Release notes prepared
- [ ] No user-facing changes
- [ ] Infrastructure requirements met
- [ ] Stakeholders informed

## Post-Deployment Activities

### Day 1 (Deployment)
- [ ] Monitor error rates and exceptions
- [ ] Check concurrency conflict metrics
- [ ] Verify database migration successful
- [ ] Test critical user flows

### Day 2-7 (Monitoring)
- [ ] Review application logs for new patterns
- [ ] Monitor database performance metrics
- [ ] Track concurrency conflict frequency
- [ ] Collect user feedback

### Week 2-4 (Stabilization)
- [ ] Analyze concurrency metrics
- [ ] Adjust alert thresholds if needed
- [ ] Document any edge cases found
- [ ] Plan performance optimization if needed

## Files Modified Summary

| File | Changes | Impact |
|------|---------|--------|
| Entities.cs | +RowVersion property | Low risk |
| TrueCommerceDbContext.cs | +Concurrency config | Low risk |
| DbContextTransactionExtensions.cs | +New file | No risk (new) |
| EventsTriageService.cs | +Transaction wrapper | Medium risk |
| AnomalyResolutionService.cs | +Transaction wrapper | Medium risk |

**Total Risk Level**: LOW to MEDIUM (well-isolated changes)

## Support & Escalation

### Who to Contact

- **Code Issues**: Development Team Lead
- **Database Issues**: Database Administrator
- **Performance Issues**: DevOps/SRE Team
- **User Impact**: Product Manager

### Emergency Rollback
If critical issues occur:
1. Revert application code
2. Revert database migration (if RowVersion causes issues)
3. Verify system stability
4. Post-mortem analysis

---

## Completion Status

- [x] Code implementation complete
- [x] Documentation complete
- [x] Migration prepared
- [ ] Unit tests written (team to implement)
- [ ] Database backup created (team to create)
- [ ] Staging deployment (team to perform)
- [ ] Production deployment (team to perform)
- [ ] Monitoring enabled (team to configure)
- [ ] Team training completed (team to schedule)

