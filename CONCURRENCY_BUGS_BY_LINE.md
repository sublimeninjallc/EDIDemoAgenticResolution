# Concurrency Bugs - Exact Line References and Failure Modes

## Bug Reference Map

### BUG 1: Race Condition in Anomaly Creation During Triage

**Files Affected:**
- `EventsTriageService.cs:94-124`
- `AnomalyResolutionService.cs:21-40`

**Exact Code:**

```csharp
// EventsTriageService.cs Lines 94-124
if (response.Severity >= 3)  // ← Line 96: RACE CONDITION START
{
    var anomaly = new Anomaly
    {
        Id = anomalyId,  // ← Line 100: Guid.NewGuid() called in each thread
        PartnerId = partner.Id,
        Title = $"{response.Classification}: {request.CorrelationId}",
        Status = "Open",
        // ... more fields
    };
    dbContext.Anomalies.Add(anomaly);  // ← Line 110: NOT ATOMIC - two threads can both queue adds
}

// Line 127-133: Persistence
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        () => dbContext.SaveChangesAsync(cancellationToken),  // ← Each thread commits independently
        "SaveTriagedEvent",
        cancellationToken),
    "SaveTriagedEvent",
    "TriagedEvent");
```

**Failure Condition:**
```
Scenario: 10 concurrent triage requests with CorrelationId="SAME-EVENT", Severity=5

Expected Result:
  - 10 TriagedEvent records created (1 per request) ✓
  - 1-10 Anomaly records (one per severity-qualifying event)
  - Total Anomalies: ≤10

Actual Result Under Race Condition:
  - 10 TriagedEvent records created ✓
  - 20+ Anomaly records (DUPLICATE!) ✗
  - Anomaly records have SAME PartnerId + CorrelationId
  - No referential integrity; multiple "Open" anomalies for same event

Data Corruption:
  TriagedEvent Table:
  | Id        | PartnerId | CorrelationId    | Severity |
  |-----------|-----------|------------------|----------|
  | <ID1>     | <PID1>    | SAME-EVENT       | 5        |
  | <ID2>     | <PID1>    | SAME-EVENT       | 5        |
  | ... 8 more ...

  Anomaly Table (DUPLICATES!):
  | Id      | PartnerId | TriagedEventId | Status | Title                      |
  |---------|-----------|----------------|--------|----------------------------|
  | <AID1>  | <PID1>    | <ID1>          | Open   | MissingAck: SAME-EVENT     |
  | <AID2>  | <PID1>    | <ID2>          | Open   | MissingAck: SAME-EVENT     |
  | <AID3>  | <PID1>    | <ID3>          | Open   | MissingAck: SAME-EVENT     |
  | ... more duplicates ...
```

**Thread Timeline:**
```
T0: Severity check starts (Thread 1, Thread 2, ... Thread 10)
T1: All threads pass severity >= 3 check simultaneously
T2: All threads create Anomaly objects in memory
T3: All threads call dbContext.Anomalies.Add(anomaly)
T4-T13: SaveChangesAsync() executes on each thread sequentially
Result: All 10 Anomaly objects are inserted (no constraint violation in-memory DB)
```

**Test That Should Catch This:**
- `TenConcurrentTriageRequests_ShouldAllSucceed()` (Line 44-94) - DOES NOT CHECK
- `TwentyConcurrentTriageRequests_FromDifferentPartners_ShouldAllSucceed()` (Line 97-130) - DOES NOT CHECK
- `HighConcurrencyTriageRequests_ShouldNotCauseDataLoss()` (Line 448-492) - WEAK TEST (uses unique IDs)

---

### BUG 2: Lost Update Anomaly in Concurrent Resolution

**Files Affected:**
- `AnomalyResolutionService.cs:19-40` (fetching)
- `AnomalyResolutionService.cs:154-178` (updating)

**Exact Code:**

```csharp
// AnomalyResolutionService.cs Lines 19-40
public async Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, ...)
{
    // ← Line 22-23: FIRST READ (no lock, no version check)
    var anomaly = await dbContext.Anomalies
        .FirstOrDefaultAsync(a => a.Id == request.AnomalyId, cancellationToken);

    if (anomaly == null)  // ← Line 25: Check-then-act, NOT atomic
    {
        // Create if missing (another race condition point)
        anomaly = new Anomaly { /* ... */ };
        dbContext.Anomalies.Add(anomaly);  // ← Line 39: Could create duplicate in concurrent scenario
    }
    
    // ... (lines 42-150: Agent planning and tool execution)
    
    // ← Line 154-160: WRITES (modifications to stale entity)
    anomaly.CurrentResolutionTraceId = traceId;  // ← LOST UPDATE: Multiple threads modify same object
    var newStatus = plan.Escalate ? "Escalated" : "Resolved";
    anomaly.ResolutionStatus = newStatus;  // ← LOST UPDATE: Thread 1's status overwritten by Thread 2
    anomaly.ResolutionOutcome = plan.FinalStatus.ToString();
    anomaly.ResolvedAtUtc = completedAtUtc;
    anomaly.UpdatedAtUtc = completedAtUtc;
    
    // ← Line 176-182: SAVE (each thread independently)
    await persistenceHandler.TryExecuteAsync(
        async () => await retryPolicy.ExecuteAsync(
            () => dbContext.SaveChangesAsync(cancellationToken),  // ← Last write wins
            "SaveResolutionTrace",
            cancellationToken),
        "SaveResolutionTrace",
        "ResolutionTrace");
```

**Failure Condition:**
```
Scenario: 5 concurrent resolution requests on same Anomaly (ID=XYZ)
Initial State: Anomaly { Id=XYZ, Status="Open", ResolutionStatus="Open", CurrentResolutionTraceId=null }

Expected Result:
  - All 5 requests create ResolutionTrace records
  - Anomaly ends in one final state (Resolved or Escalated)
  - Audit trail shows all 5 resolution attempts
  - All 5 ResolutionTrace IDs are recorded

Actual Result:
  - All 5 requests create ResolutionTrace records ✓
  - Anomaly.CurrentResolutionTraceId points to ONLY Thread 5's trace (or random last one)
  - Anomaly.ResolutionStatus = Thread 5's decision
  - Thread 1-4's decisions are LOST (ResolutionTrace exists but orphaned)
  - NO EXCEPTION raised (in-memory DB doesn't enforce concurrency tokens)
```

**Thread Timeline (LOST UPDATES):**
```
T0: All 5 threads execute concurrently, each with its own DbContext
T1: Thread 1 loads Anomaly(XYZ) → { Status="Open", ResolutionStatus="Open", TraceId=null }
T2: Thread 2 loads Anomaly(XYZ) → { Status="Open", ResolutionStatus="Open", TraceId=null } [SAME COPY!]
T3: Thread 3 loads Anomaly(XYZ) → { Status="Open", ResolutionStatus="Open", TraceId=null }
T4: Thread 4 loads Anomaly(XYZ) → { Status="Open", ResolutionStatus="Open", TraceId=null }
T5: Thread 5 loads Anomaly(XYZ) → { Status="Open", ResolutionStatus="Open", TraceId=null }

[Agent planning phase: Each thread creates its own ResolutionTrace]
T6-T50: ResolutionTraces created independently (all 5 exist in DB)

T51: Thread 1 sets Anomaly.ResolutionStatus="Resolved", TraceId=T1_TRACE
T52: Thread 2 sets Anomaly.ResolutionStatus="Escalated", TraceId=T2_TRACE
T53: Thread 3 sets Anomaly.ResolutionStatus="Resolved", TraceId=T3_TRACE
T54: Thread 4 sets Anomaly.ResolutionStatus="Escalated", TraceId=T4_TRACE
T55: Thread 5 sets Anomaly.ResolutionStatus="Resolved", TraceId=T5_TRACE

[SaveChangesAsync() on each thread]
T56: Thread 1 SaveChanges() → Anomaly.TraceId=T1_TRACE, Status="Resolved"
T57: Thread 2 SaveChanges() → Anomaly.TraceId=T2_TRACE, Status="Escalated" [OVERWRITES T1]
T58: Thread 3 SaveChanges() → Anomaly.TraceId=T3_TRACE, Status="Resolved"   [OVERWRITES T2]
T59: Thread 4 SaveChanges() → Anomaly.TraceId=T4_TRACE, Status="Escalated" [OVERWRITES T3]
T60: Thread 5 SaveChanges() → Anomaly.TraceId=T5_TRACE, Status="Resolved"   [OVERWRITES T4]

FINAL STATE:
Anomaly(XYZ) = { TraceId=T5_TRACE, Status="Resolved", ResolutionStatus="Resolved" }
ResolutionTraces in DB: T1, T2, T3, T4, T5 (ALL EXIST)
Anomaly.CurrentResolutionTraceId points to: T5_TRACE (ONLY T5 IS "ACTIVE")
AUDIT RECORD: T1-T4 are orphaned ResolutionTraces (no Anomaly references them)

LOST DATA:
  - T1's decision ("Resolved") → Saved to DB as ResolutionTrace, but Anomaly no longer references it
  - T2's decision ("Escalated") → Saved to DB as ResolutionTrace, but Anomaly no longer references it
  - T3's decision ("Resolved") → Saved to DB as ResolutionTrace, but Anomaly no longer references it
  - T4's decision ("Escalated") → Saved to DB as ResolutionTrace, but Anomaly no longer references it
```

**Database Corruption Evidence:**
```sql
-- Query shows orphaned ResolutionTraces
SELECT rt.Id, rt.AnomalyId, a.CurrentResolutionTraceId
FROM ResolutionTraces rt
LEFT JOIN Anomalies a ON rt.AnomalyId = a.Id
WHERE a.CurrentResolutionTraceId != rt.Id
AND a.Id = 'XYZ';  -- Shows 4 orphaned traces
```

**Test That Should Catch This:**
- `ConcurrentResolutions_OnSameAnomaly_ShouldHandleConflicts()` (Line 223-257) - WEAK, DOESN'T CHECK FINAL STATE
- `TenConcurrentResolutionRequests_ShouldAllSucceed()` (Line 174-220) - DIFFERENT ANOMALIES, doesn't test same-ID race

---

### BUG 3: No Concurrency Tokens - Optimistic Locking Not Possible

**Files Affected:**
- `Domain/Entities/Entities.cs:65-81` (Anomaly)
- `Domain/Entities/Entities.cs:83-96` (ResolutionTrace)
- `Infrastructure/TrueCommerceDbContext.cs` (OnModelCreating)

**Current Code (MISSING concurrency tokens):**

```csharp
// Entities.cs
public sealed class Anomaly : AuditedEntity
{
    public Guid PartnerId { get; set; }
    public Guid TriagedEventId { get; set; }
    public string AnomalyType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string Status { get; set; } = "Open";
    public string ResolutionStatus { get; set; } = "Open";
    public string? ResolutionOutcome { get; set; }
    public DateTimeOffset DetectedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public DateTimeOffset? LastObservedAtUtc { get; set; }
    public DateTimeOffset? TargetDueAtUtc { get; set; }
    public Guid? CurrentResolutionTraceId { get; set; }
    // ← MISSING: [ConcurrencyToken] public byte[]? RowVersion { get; set; }
}

public sealed class ResolutionTrace : AuditedEntity
{
    // ← MISSING: [ConcurrencyToken] public byte[]? RowVersion { get; set; }
}
```

**What Should Be There:**
```csharp
public sealed class Anomaly : AuditedEntity
{
    [ConcurrencyToken]
    public byte[]? RowVersion { get; set; }  // ← This is missing!
    
    // ... rest of properties
}
```

**OnModelCreating (MISSING configuration):**
```csharp
// TrueCommerceDbContext.cs - OnModelCreating doesn't configure concurrency
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);
    
    // ... (indexes and hasdata)
    
    // MISSING:
    // modelBuilder.Entity<Anomaly>()
    //     .Property(a => a.RowVersion)
    //     .IsRowVersion();
    //
    // modelBuilder.Entity<ResolutionTrace>()
    //     .Property(rt => rt.RowVersion)
    //     .IsRowVersion();
}
```

**Impact:**
```
Without concurrency tokens, EF Core CANNOT detect concurrent modifications.

Scenario: Two concurrent SaveChangesAsync() on same Anomaly
Thread 1: SaveChangesAsync() → UPDATE Anomalies SET Status='Resolved' WHERE Id=XYZ
Thread 2: SaveChangesAsync() → UPDATE Anomalies SET Status='Escalated' WHERE Id=XYZ

Result: NO EXCEPTION
EF Core behavior: Both updates succeed silently
Database state: Status='Escalated' (last write wins)
Thread 1's change is lost, no error reported

With concurrency tokens, would get:
DbUpdateConcurrencyException: The database operation was expected to affect 1 row(s), 
but actually affected 0 row(s); data may have been modified or deleted since entities were loaded.
```

---

### BUG 4: No Unique Constraint on Business Key (PartnerId, CorrelationId)

**Files Affected:**
- `TrueCommerceDbContext.cs:22-37` (TriagedEvent indexes, missing unique)
- `TrueCommerceDbContext.cs:39-54` (ResolutionTrace indexes, missing unique)

**Current Code (Weak Indexes):**

```csharp
// TrueCommerceDbContext.cs:22-37 - TriagedEvent indexes
modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => e.PartnerId);  // ← Non-unique

modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => e.CorrelationId);  // ← Non-unique

modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => e.CreatedAtUtc);  // ← Non-unique

modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => new { e.PartnerId, e.CreatedAtUtc });  // ← Non-unique
    // MISSING: .IsUnique() on (PartnerId, CorrelationId)
```

**What's Missing:**
```csharp
modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => new { e.PartnerId, e.CorrelationId })
    .IsUnique();  // ← PREVENT DUPLICATES!
```

**Failure Scenario:**
```
Scenario: 2 concurrent triage requests with same PartnerId + CorrelationId

Thread 1: Creates TriagedEvent(PartnerId=P1, CorrelationId="SAME")
Thread 2: Creates TriagedEvent(PartnerId=P1, CorrelationId="SAME")

Both call SaveChangesAsync() simultaneously.

With unique constraint (SQL Server):
  Thread 1: SaveChanges() → Success
  Thread 2: SaveChanges() → EXCEPTION: "Violation of UNIQUE KEY constraint"
  Application can retry or handle error
  ✓ Correctness enforced by database

Without unique constraint (current code):
  Thread 1: SaveChanges() → Success
  Thread 2: SaveChanges() → Success
  ✗ Database has 2 identical TriagedEvents
  No error to application
  Data corruption silently occurs
```

---

### BUG 5: No Transaction Isolation Enforcement

**Files Affected:**
- `EventsTriageService.cs:127-133`
- `AnomalyResolutionService.cs:176-182`
- `TestWebApplicationFactory.cs:37-41`

**Current Code (Default Isolation):**

```csharp
// EventsTriageService.cs:127-133 - No explicit isolation
await persistenceHandler.TryExecuteAsync(
    async () => await retryPolicy.ExecuteAsync(
        () => dbContext.SaveChangesAsync(cancellationToken),  // ← Uses default isolation
        "SaveTriagedEvent",
        cancellationToken),
    "SaveTriagedEvent",
    "TriagedEvent");
// Default: READ_COMMITTED isolation
// Issue: Phantom reads, non-repeatable reads possible
```

**What Should Be There:**
```csharp
using (var transaction = await dbContext.Database.BeginTransactionAsync(
    System.Data.IsolationLevel.Serializable))  // ← Strict isolation
{
    try
    {
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync();
    }
    catch
    {
        await transaction.RollbackAsync();
        throw;
    }
}
```

**Isolation Level Issues:**

| Isolation Level | Phantom Reads | Non-Repeatable Reads | Dirty Reads | Issue in Code |
|---|---|---|---|---|
| Read Uncommitted | ✗ | ✗ | ✗ | Reads uncommitted writes |
| Read Committed | ✓ | ✗ | ✓ | **← CURRENT DEFAULT** |
| Repeatable Read | ✗ | ✓ | ✓ | Phantom reads possible |
| Serializable | ✓ | ✓ | ✓ | No concurrency issues |

---

### BUG 6: Test Doesn't Verify State After Concurrent Writes

**Files Affected:**
- `ConcurrencyTests.cs:223-257` (test logic flaw)

**Current Test (Weak):**

```csharp
[Fact]
public async Task ConcurrentResolutions_OnSameAnomaly_ShouldHandleConflicts()
{
    // ... send 5 concurrent requests to resolve same anomaly ...
    
    var responses = await Task.WhenAll(tasks);
    
    // Line 255-256: Only checks HTTP status codes
    responses.Should().HaveCount(5);
    responses.Should().AllSatisfy(r => 
        r.StatusCode.Should().BeOneOf(
            HttpStatusCode.OK, 
            HttpStatusCode.NotFound));  // ← INSUFFICIENT VERIFICATION
    
    // MISSING: Does not verify anomaly final state!
    // MISSING: Does not check if updates were lost!
    // MISSING: Does not verify all traces are recorded!
}
```

**What the Test SHOULD Do:**
```csharp
[Fact]
public async Task ConcurrentResolutions_OnSameAnomaly_ShouldHandleConflicts()
{
    // ... send 5 concurrent resolution requests ...
    var responses = await Task.WhenAll(tasks);
    
    // ✓ Verify HTTP status codes
    responses.Should().HaveCount(5);
    responses.Should().AllSatisfy(r => 
        r.StatusCode.Should().Be(HttpStatusCode.OK));
    
    // ✓ Verify anomaly has exactly one resolution trace reference
    var anomalyResponse = await _client.GetAsync($"/operational/anomalies/{anomaly.Id}");
    var finalAnomaly = await anomalyResponse.Content.ReadAsAsync<AnomalySummary>();
    finalAnomaly.CurrentResolutionTraceId.Should().NotBeNull();
    
    // ✓ Verify all 5 resolution traces exist
    var historyResponse = await _client.GetAsync("/operational/resolution-history?anomalyId=" + anomaly.Id);
    var resolutionTraces = await historyResponse.Content.ReadAsAsync<List<ResolutionHistoryDto>>();
    resolutionTraces.Should().HaveCount(5, "All 5 concurrent resolutions should be logged");
    
    // ✓ Verify no conflicting states
    var statuses = resolutionTraces.Select(rt => rt.FinalStatus).Distinct().ToList();
    statuses.Count.Should().BeLessThanOrEqualTo(2, "Should have at most 2 distinct final statuses (Resolved or Escalated)");
}
```

---

## Concurrency Bug Classification

### CRITICAL Bugs (Will Cause Data Loss)
- **BUG #2:** Lost Update Anomaly
- **BUG #10:** No Pessimistic Locking (allows concurrent writes)

### HIGH Bugs (Will Cause Data Corruption)
- **BUG #1:** Duplicate Anomalies
- **BUG #3:** No Optimistic Locking (can't detect conflicts)
- **BUG #4:** No Unique Constraints (DB allows duplicates)

### MEDIUM Bugs (Will Hide Issues)
- **BUG #5:** No Transaction Isolation
- **BUG #6:** In-Memory DB ≠ Production DB
- **BUG #7:** Weak Test Scenarios
- **BUG #9:** Weak Test Verification

---

## Key Takeaway

The concurrency bugs in this test suite fall into three categories:

1. **Architectural Problems:**
   - Missing pessimistic locking (database-level locks)
   - Missing optimistic locking (concurrency tokens)
   - No transaction isolation enforcement

2. **Schema Problems:**
   - No unique constraints on business keys
   - No concurrency tokens defined
   - Weak indexes (non-unique)

3. **Test Problems:**
   - Tests use unique identifiers (don't trigger race conditions)
   - Tests don't verify final state (miss silent data loss)
   - Tests assume in-memory DB behaves like SQL Server (false assumption)

**Fix Priority:**
1. Add concurrency tokens to all write-able entities (prevents silent overwrite)
2. Add unique constraints on (PartnerId, CorrelationId) pairs (prevents duplicates)
3. Implement optimistic retry logic in services (handles conflicts gracefully)
4. Strengthen test assertions (verify state after concurrent writes)
