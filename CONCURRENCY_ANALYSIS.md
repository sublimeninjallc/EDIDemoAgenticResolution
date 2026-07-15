# ConcurrencyTests.cs - Detailed Bug Analysis

## Overview
The ConcurrencyTests.cs file contains **10 integration tests** that attempt to validate concurrent request handling, but each test has **fundamental concurrency bugs** due to:
1. Missing optimistic locking / concurrency tokens
2. Race conditions in check-then-act patterns
3. No transaction isolation level enforcement
4. Lost update anomalies from concurrent writes
5. Duplicate data insertion under concurrency

---

## BUG #1: Race Condition in Anomaly Creation (EventsTriageService, Lines 94-124)

### Location
`EventsTriageService.cs` Lines 94-124 + `AnomalyResolutionService.cs` Lines 21-40

### Problem
**Two or more concurrent triage requests with the same severity threshold can create multiple Anomalies for the same logical event.**

### Root Cause
```csharp
// EventsTriageService.cs:94-110
if (response.Severity >= 3)
{
    var anomaly = new Anomaly
    {
        Id = anomalyId,
        PartnerId = partner.Id,
        Title = $"{response.Classification}: {request.CorrelationId}",
        Status = "Open",
        Severity = response.Severity,
        // ... more fields
    };
    dbContext.Anomalies.Add(anomaly);  // Line 110 - NO unique constraint check
}
```

**The check-then-act pattern is NOT atomic:**
- Thread 1: Evaluates `severity >= 3` ✓ → queues add
- Thread 2: Evaluates `severity >= 3` ✓ → queues add (simultaneously)
- Thread 1: Calls `dbContext.SaveChangesAsync()` → Creates Anomaly #1
- Thread 2: Calls `dbContext.SaveChangesAsync()` → Creates Anomaly #2

**Result:** Two Anomaly records with same `PartnerId + CorrelationId`, violating logical consistency.

### Test Impact
- **Test:** `TenConcurrentTriageRequests_ShouldAllSucceed()` (Line 44-94)
- **Expected:** 10 unique TriagedEvents, ≤10 Anomalies (one per severity-qualifying event)
- **Actual:** 10 unique TriagedEvents, but **potentially 20+ duplicate Anomalies** if timing creates race condition

### Failure Scenario
```
Time  Thread 1                          Thread 2
----  --------                          --------
T1    severity=5 >= 3? YES              -
T2    -                                 severity=5 >= 3? YES
T3    dbContext.Anomalies.Add(anom1)    -
T4    -                                 dbContext.Anomalies.Add(anom2)
T5    SaveChangesAsync() → Anom1        -
T6    -                                 SaveChangesAsync() → Anom2
      [Database now has 2 anomalies for same CorrelationId]
```

---

## BUG #2: Lost Update Anomaly in Concurrent Resolution (AnomalyResolutionService, Lines 19-199)

### Location
`AnomalyResolutionService.cs` Lines 19-40, 154-160

### Problem
**When 5 concurrent resolution requests target the same Anomaly, the last write wins and overwrites previous state changes.**

### Root Cause
```csharp
// AnomalyResolutionService.cs:22-23
var anomaly = await dbContext.Anomalies
    .FirstOrDefaultAsync(a => a.Id == request.AnomalyId, cancellationToken);

// ... no locking, no version checking ...

// AnomalyResolutionService.cs:154-160
anomaly.CurrentResolutionTraceId = traceId;
var newStatus = plan.Escalate ? "Escalated" : "Resolved";
anomaly.ResolutionStatus = newStatus;
anomaly.ResolutionOutcome = plan.FinalStatus.ToString();
anomaly.ResolvedAtUtc = completedAtUtc;
anomaly.UpdatedAtUtc = completedAtUtc;
// SaveChangesAsync() on line 178 will save this modified copy
```

**No concurrency tokens or optimistic locking:**

### Test Impact
- **Test:** `ConcurrentResolutions_OnSameAnomaly_ShouldHandleConflicts()` (Line 223-257)
- **Expected:** All 5 requests succeed, Anomaly ends in one consistent state
- **Actual:** All 5 requests save, but **only the last thread's modifications persist**

### Failure Scenario
```
Anomaly State: { Status="Open", ResolutionStatus="Open", ResolvedAtUtc=null, CurrentResolutionTraceId=null }

Time  Thread 1           Thread 2           Thread 3           Thread 4           Thread 5
----  ---------          ---------          ---------          ---------          ---------
T1    Fetch Anom         -                  -                  -                  -
T2    -                  Fetch Anom         -                  -                  -
T3    -                  -                  Fetch Anom         -                  -
T4    -                  -                  -                  Fetch Anom         -
T5    -                  -                  -                  -                  Fetch Anom

[All threads have loaded the same stale copy with Status="Open"]

T6    Set Status=Res,    -                  -                  -                  -
      TraceId=T1         -                  -                  -                  -
T7    -                  Set Status=Esc,    -                  -                  -
      -                  TraceId=T2         -                  -                  -
T8    -                  -                  Set Status=Res,    -                  -
      -                  -                  TraceId=T3         -                  -
T9    SaveChanges()      -                  -                  -                  -
      writes TraceId=T1  -                  -                  -                  -
T10   -                  SaveChanges()      -                  -                  -
      -                  writes TraceId=T2 (OVERWRITES T1)      -
T11   -                  -                  SaveChanges()      -                  -
      -                  -                  writes TraceId=T3 (OVERWRITES T2)
...
T14   -                  -                  -                  -                  SaveChanges()
      -                  -                  -                  -                  writes TraceId=T5 (FINAL STATE)

[Database state shows only T5's changes; T1-T4 are completely lost]
ResolutionTrace records for T1-T4 exist in DB, but Anomaly.CurrentResolutionTraceId only points to T5
```

---

## BUG #3: No Optimistic Locking / Concurrency Tokens

### Location
All entity definitions in `Domain/Entities/Entities.cs` (no `[ConcurrencyToken]` attribute)

### Problem
**EF Core doesn't detect concurrent modifications because entities lack concurrency tokens.**

### Root Cause
```csharp
// Entities.cs - No concurrency tokens defined
public sealed class Anomaly : AuditedEntity
{
    public Guid PartnerId { get; set; }
    public string Status { get; set; } = "Open";
    // NO: [ConcurrencyToken] public byte[]? RowVersion { get; set; }
}

public sealed class ResolutionTrace : AuditedEntity
{
    // NO: [ConcurrencyToken] public byte[]? RowVersion { get; set; }
}
```

**Expected implementation:**
```csharp
public sealed class Anomaly : AuditedEntity
{
    [ConcurrencyToken]
    public byte[]? RowVersion { get; set; }
    
    // ... other properties
}
```

### Impact
- No `DbUpdateConcurrencyException` is raised when concurrent modifications occur
- Services cannot implement optimistic retry logic
- Silent data loss from lost update anomalies

### Test Impact
- **Tests affected:** All tests with concurrent writes
  - `TenConcurrentResolutionRequests_ShouldAllSucceed()` (Line 174-220)
  - `ConcurrentResolutions_OnSameAnomaly_ShouldHandleConflicts()` (Line 223-257)
  - `MixedConcurrentOperations_ReadWriteRead_ShouldAllSucceed()` (Line 326-370)

---

## BUG #4: Transaction Isolation Not Enforced (Check-Read-Act Pattern)

### Location
`EventsTriageService.cs` Lines 54-56 (and similar patterns in AnomalyResolutionService)

### Problem
**Concurrent threads can query for a canonical event simultaneously, both find it missing, and both create duplicate TriagedEvent records.**

### Root Cause
```csharp
// EventsTriageService.cs:54-56
var canonicalEvent = await dbContext.CanonicalEvents
    .AsNoTracking()  // NO LOCK HINT!
    .FirstOrDefaultAsync(
        item => item.PartnerId == partner.Id && 
                item.CorrelationId == request.CorrelationId, 
        cancellationToken);

// Line 63 - if null, cannonicalEventId = Guid.Empty
// NO unique constraint on TriagedEvent(PartnerId, CorrelationId)
```

### Failure Scenario
```
Time  Thread 1                              Thread 2
----  ---------                             ---------
T1    Query CanonicalEvent (corr=XYZ)      -
T2    Result: NOT FOUND                     -
T3    -                                     Query CanonicalEvent (corr=XYZ)
T4    -                                     Result: NOT FOUND (same state as T2)
T5    Create TriagedEvent(XYZ)              -
T6    SaveChangesAsync()                    -
T7    -                                     Create TriagedEvent(XYZ)
T8    -                                     SaveChangesAsync()
      [Database now has 2 TriagedEvent records with same CorrelationId]
```

### Test Impact
- **Test:** `ConcurrentTriageAndRead_ShouldMaintainConsistency()` (Line 401-445)
- Expected: ≤1 TriagedEvent per CorrelationId
- Actual: Could have 2+ TriagedEvents with same PartnerId + CorrelationId

---

## BUG #5: No Unique Constraints on Business Key Columns

### Location
`TrueCommerceDbContext.cs` - OnModelCreating, no unique constraints defined

### Problem
**The database schema allows duplicate records with the same business identity.**

### Root Cause
```csharp
// TrueCommerceDbContext.cs:OnModelCreating
// No unique constraints like:
// modelBuilder.Entity<TriagedEvent>()
//     .HasIndex(e => new { e.PartnerId, e.CorrelationId })
//     .IsUnique();
```

### Impact
- Concurrent inserts of same (PartnerId, CorrelationId) pair are NOT rejected by database
- Application must rely on distributed locking or optimistic locking
- Without either, duplicates are silently created

### Test Impact
- **All triage tests:** Can create duplicate TriagedEvents under concurrency
- **All resolution tests:** Can create duplicate ResolutionTraces

---

## BUG #6: TestWebApplicationFactory Misses Unique Constraints

### Location
`TestWebApplicationFactory.cs` Lines 37-41

### Problem
**The in-memory test database doesn't enforce unique constraints that production database would have.**

### Analysis
```csharp
// TestWebApplicationFactory.cs:37-41
services.AddDbContext<TrueCommerceDbContext>(options =>
    options
        .UseInMemoryDatabase(_databaseName)  // In-memory DB ≠ SQL Server constraints
        .EnableSensitiveDataLogging(),
    ServiceLifetime.Scoped);
```

**EF Core's in-memory database:**
- Does NOT enforce unique constraints by default
- Does NOT enforce foreign key constraints
- Each DbContext can modify entities without cross-context synchronization

### Impact
- Tests pass with in-memory DB but fail in production with SQL Server
- Hidden concurrency bugs only appear in production

---

## BUG #7: DbContext Scope Isolation - Good, But Not Transactional

### Location
`TestWebApplicationFactory.cs` Line 41 (`ServiceLifetime.Scoped`)

### Analysis
```csharp
services.AddDbContext<TrueCommerceDbContext>(options => ..., ServiceLifetime.Scoped);
```

**Good:** Each HTTP request gets its own DbContext instance (not shared)
**Bad:** Each request's SaveChangesAsync() is a separate transaction; concurrent transactions don't see each other's changes until commit

### Impact
- Transactions don't see dirty reads from other threads
- But queries execute at READ_COMMITTED isolation (default)
- Non-repeatable reads and phantom reads are possible

---

## BUG #8: HighConcurrencyTriageRequests_ShouldNotCauseDataLoss Test Logic Flaw

### Location
`ConcurrencyTests.cs` Lines 448-492

### Problem
**Test sends 15 concurrent requests, verifies responses, then checks history - but doesn't catch the race condition that occurs during the concurrent writes.**

### Analysis
```csharp
// Lines 454-478: Send 15 concurrent triage requests
for (int i = 0; i < 15; i++)
{
    var correlationId = $"HIGH-CONCURRENCY-{Guid.NewGuid()}";  // Line 456: GOOD - unique IDs
    correlationIds.Add(correlationId);
    // ... triage requests with UNIQUE correlation IDs
}

// Line 484: Query history AFTER all writes complete
var history = await _client.GetAsync("/operational/triage-history?limit=100");
// This gives false confidence that all data persisted correctly
```

**The test is too weak:**
- It uses unique CorrelationIds, so it doesn't test the duplicate scenario
- It only checks that "all correlation IDs are in history"
- It doesn't check for duplicates, lost updates, or state inconsistencies

### What it should test:
```csharp
// Send 15 requests with SAME correlationId to trigger the race condition
// Verify: exactly 1 TriagedEvent exists
// Verify: exactly 1 Anomaly exists (if severity >= 3)
// Verify: no duplicate or conflicting records
```

---

## BUG #9: ConcurrentResolutions_OnSameAnomaly Test Doesn't Verify Final State

### Location
`ConcurrencyTests.cs` Lines 223-257

### Problem
**Test only checks that requests don't error; it doesn't verify the anomaly ends in a consistent state.**

### Analysis
```csharp
// Lines 233-250: Send 5 concurrent resolution requests for SAME anomaly
for (int i = 0; i < 5; i++)
{
    var resolutionRequest = new AnomalyResolutionRequest
    {
        AnomalyId = anomaly.Id,  // SAME anomaly for all 5 threads
        // ...
    };
    tasks.Add(_client!.PostAsJsonAsync("/anomalies/resolve", resolutionRequest));
}

// Lines 252-256: Verify responses
var responses = await Task.WhenAll(tasks);
responses.Should().AllSatisfy(r => 
    r.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound));
// MISSING: Verify anomaly final state!
```

**What it should do:**
```csharp
// After all 5 concurrent resolutions complete:
var finalAnomaly = await _client.GetAsync($"/operational/anomalies/{anomaly.Id}");
var anomalyData = await finalAnomaly.Content.ReadAsAsync<AnomalySummary>();

// Verify exactly ONE ResolutionTrace is referenced
anomalyData.CurrentResolutionTraceId.Should().NotBeNull();

// Verify status is consistent
anomalyData.ResolutionStatus.Should().BeOneOf("Resolved", "Escalated");

// Verify all 5 ResolutionTrace records exist in audit trail
var historyResponse = await _client.GetAsync("/operational/resolution-history");
var history = await historyResponse.Content.ReadAsAsync<List<ResolutionHistoryDto>>();
var anomalyTraces = history.Where(h => h.AnomalyId == anomaly.Id).ToList();
anomalyTraces.Should().HaveCount(5);  // All 5 should be logged
```

---

## BUG #10: No Distributed Locking or Pessimistic Concurrency Control

### Location
Entire `AnomalyResolutionService.cs` and `EventsTriageService.cs`

### Problem
**No use of database-level locking to prevent concurrent modifications to the same record.**

### Missing Implementation
```csharp
// AnomalyResolutionService.cs - SHOULD look like:
public async Task<AnomalyResolutionResponse> ResolveAsync(...)
{
    using (var transaction = dbContext.Database.BeginTransaction())
    {
        try
        {
            // Fetch with FOR UPDATE lock (SQL Server: UPDLOCK hint)
            var anomaly = await dbContext.Anomalies
                .FromSqlInterpolated($"""
                    SELECT * FROM Anomalies WITH (UPDLOCK, HOLDLOCK) 
                    WHERE Id = {request.AnomalyId}
                """)
                .FirstOrDefaultAsync();  // Blocks concurrent reads

            // Only this thread can modify the anomaly now
            anomaly.ResolutionStatus = "Resolved";
            await dbContext.SaveChangesAsync();
            
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync();
            // Retry or return conflict response
        }
    }
}
```

### Impact
- Without distributed locks, concurrent threads race to update the same anomaly
- All 5 concurrent resolutions can modify and save independently
- Database sees 5 separate transactions modifying same row
- Last write wins (lost update anomaly)

---

## Summary Table of Bugs

| # | Test(s) Affected | Bug Type | Severity | Root Cause |
|---|---|---|---|---|
| 1 | TenConcurrentTriageRequests, TwentyConcurrentTriageRequests | Duplicate Anomalies | HIGH | No atomic check-then-act; no unique constraint |
| 2 | ConcurrentResolutions_OnSameAnomaly | Lost Update Anomaly | CRITICAL | No optimistic locking; concurrent modifications overwrite each other |
| 3 | All write tests | No Concurrency Tokens | HIGH | Entities lack `[ConcurrencyToken]` attribute |
| 4 | ConcurrentTriageAndRead | Duplicate TriagedEvents | HIGH | No transaction isolation; no unique constraint on business key |
| 5 | All write tests | No Unique Constraints | HIGH | Database schema allows duplicates |
| 6 | All write tests | In-Memory DB ≠ Production | MEDIUM | EF Core in-memory DB doesn't enforce constraints |
| 7 | All tests | Default Isolation Level | MEDIUM | No explicit transaction isolation (READ_COMMITTED) |
| 8 | HighConcurrencyTriageRequests | Weak Test | MEDIUM | Test uses unique IDs; doesn't trigger race condition |
| 9 | ConcurrentResolutions_OnSameAnomaly | Weak Test | HIGH | Test doesn't verify final state |
| 10 | All write tests | No Locking | CRITICAL | No pessimistic (database) locking; no optimistic retry logic |

---

## Recommended Fixes

### Fix #1: Add Concurrency Tokens to Entities
```csharp
public sealed class Anomaly : AuditedEntity
{
    [ConcurrencyToken]
    public byte[]? RowVersion { get; set; }
    // ...
}
```

### Fix #2: Add Unique Constraints
```csharp
modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => new { e.PartnerId, e.CorrelationId })
    .IsUnique();
    
modelBuilder.Entity<Anomaly>()
    .HasIndex(a => new { a.PartnerId, a.CurrentResolutionTraceId })
    .IsUnique();
```

### Fix #3: Implement Optimistic Retry in Services
```csharp
for (int attempt = 0; attempt < 3; attempt++)
{
    try
    {
        await dbContext.SaveChangesAsync();
        break;
    }
    catch (DbUpdateConcurrencyException ex)
    {
        if (attempt == 2) throw;
        // Reload and retry
        foreach (var entry in ex.Entries)
        {
            await entry.ReloadAsync();
        }
    }
}
```

### Fix #4: Add Pessimistic Locking for Critical Sections
```csharp
var anomaly = await dbContext.Anomalies
    .FromSql($"SELECT * FROM Anomalies WITH (UPDLOCK) WHERE Id = {id}")
    .FirstOrDefaultAsync();
```

### Fix #5: Strengthen Tests
```csharp
// Test with SAME correlationId, not unique IDs
// Verify final state, not just response codes
// Check for duplicates and lost updates
```
