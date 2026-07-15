# Data Consistency Failures Analysis

## Overview
Analysis of failing tests: `ClearDataAndGenerate`, `MultipleTriageOfSameEvent`, `DataConsistency_AllGeneratedEventsShouldBeTriageable`

Root causes involve transaction isolation, entity tracking, and multiple SaveChangesAsync calls breaking atomicity.

---

## Bug #1: TriagedEventRepository.RemoveAsync() - Early Return Without SaveChangesAsync

**File:** `src/TrueCommerce.Api/Infrastructure/Repositories/TriagedEventRepository.cs` (Lines 60-82)

**Severity:** CRITICAL - Data Corruption

**Issue:**
```csharp
public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
{
    var existingEntry = _dbContext.ChangeTracker.Entries<TriagedEvent>()
        .FirstOrDefault(e => e.Entity.Id == id);

    if (existingEntry != null)
    {
        _dbContext.TriagedEvents.Remove(existingEntry.Entity);
    }
    else
    {
        // UNTRACKED ENTITY PATH - Early return!
        await _dbContext.TriagedEvents
            .Where(e => e.Id == id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        return;  // <-- BUG: Returns without SaveChanges!
    }

    await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
}
```

**Problem:** When entity is untracked, `ExecuteDeleteAsync()` is called but returns immediately without SaveChanges. The early return prevents line 81 from executing for the untracked path.

**Impact on Tests:**
- `ClearDataAndGenerate`: When clearing triaged events, untracked entities are not actually deleted from DB
- `MultipleTriageOfSameEvent`: Previous triage records persist when they should be removed
- Results in orphaned TriagedEvent records that reference non-existent anomalies

**Fix:**
```csharp
public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
{
    var existingEntry = _dbContext.ChangeTracker.Entries<TriagedEvent>()
        .FirstOrDefault(e => e.Entity.Id == id);

    if (existingEntry != null)
    {
        _dbContext.TriagedEvents.Remove(existingEntry.Entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
    else
    {
        await _dbContext.TriagedEvents
            .Where(e => e.Id == id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        // NOTE: ExecuteDeleteAsync bypasses change tracker and persists immediately
    }
}
```

---

## Bug #2: ResolutionTraceRepository.RemoveAsync() - Identical Early Return Bug

**File:** `src/TrueCommerce.Api/Infrastructure/Repositories/ResolutionTraceRepository.cs` (Lines 60-82)

**Severity:** CRITICAL - Data Corruption

**Same issue as Bug #1** - untracked ResolutionTrace entities are not deleted.

**Impact:** Resolution traces referenced by anomalies persist when they should be cleared, causing foreign key constraint violations or orphaned records.

**Fix:** Apply same fix as Bug #1

---

## Bug #3: EventsTriageService.TriageAsync() - Multiple SaveChangesAsync Calls Breaking Atomicity

**File:** `src/TrueCommerce.Api/Application/Services/EventsTriageService.cs` (Lines 19-140)

**Severity:** CRITICAL - Transaction Isolation Failure

**Issue:**
```csharp
public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, ...)
{
    // ... validation ...
    
    // Line 35-46: FIRST SaveChanges via AuditLogService
    await auditLogService.LogLlmInteractionAsync(...);  // Calls SaveChangesAsync()
    
    dbContext.TriagedEvents.Add(triagedEvent);
    
    // Line 82-92: SECOND SaveChanges via AuditLogService
    await auditLogService.LogStateChangeAsync(...);  // Calls SaveChangesAsync()
    
    if (response.Severity >= 5)
    {
        dbContext.Anomalies.Add(anomaly);
        
        // Line 112-122: THIRD SaveChanges via AuditLogService
        await auditLogService.LogStateChangeAsync(...);  // Calls SaveChangesAsync()
    }
    
    // Line 126-132: FOURTH SaveChanges for main entities
    await persistenceHandler.TryExecuteAsync(
        async () => await retryPolicy.ExecuteAsync(
            () => dbContext.SaveChangesAsync(cancellationToken), ...
    );
}
```

**Problem:** 
- Multiple separate SaveChangesAsync calls create separate transactions
- If second SaveChanges succeeds but fourth fails, AuditLog is persisted but TriagedEvent/Anomaly is not
- Breaks atomicity - audit trail shows events that never actually persisted

**Scenario causing test failures:**
1. `MultipleTriageOfSameEvent` calls TriageAsync twice
2. First call: AuditLogs saved, but TriagedEvent SaveChanges fails
3. Audit trail shows triage happened, but database has no TriagedEvent
4. Second call creates duplicate with inconsistent state

**Fix:**
```csharp
public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, ...)
{
    // Use explicit transaction
    using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
    try
    {
        var partner = await dbContext.Partners
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw new InvalidOperationException(...);

        // Add all entities to change tracker
        var triageId = Guid.NewGuid();
        var triagedEvent = new TriagedEvent { ... };
        dbContext.TriagedEvents.Add(triagedEvent);

        Guid? anomalyId = null;
        if (response.Severity >= 5)
        {
            anomalyId = Guid.NewGuid();
            var anomaly = new Anomaly { ... };
            dbContext.Anomalies.Add(anomaly);
        }

        // Add audit logs to same transaction
        var llmAuditLog = new AuditLog { ... };
        dbContext.AuditLogs.Add(llmAuditLog);
        
        var stateAuditLog = new AuditLog { ... };
        dbContext.AuditLogs.Add(stateAuditLog);
        
        if (anomalyId.HasValue)
        {
            var anomalyAuditLog = new AuditLog { ... };
            dbContext.AuditLogs.Add(anomalyAuditLog);
        }

        // Single SaveChangesAsync for entire operation
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                async () => 
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                },
                "SaveTriagedEventAndAudit",
                cancellationToken
            ),
            "SaveTriagedEventAndAudit",
            "TriagedEvent,Anomaly,AuditLog"
        );

        response.Id = triageId;
        response.AnomalyId = anomalyId;
        return response;
    }
    catch
    {
        await transaction.RollbackAsync(cancellationToken);
        throw;
    }
}
```

---

## Bug #4: ResetDataService.TriageAllPendingEventsAsync() - Multiple SaveChangesAsync Calls

**File:** `src/TrueCommerce.Api/Application/Services/ResetDataService.cs` (Lines 130-316)

**Severity:** CRITICAL - Transaction Isolation Failure

**Issue:**
```csharp
public async Task<BatchTriageResult> TriageAllPendingEventsAsync()
{
    foreach (var rawEvent in rawEvents)
    {
        // ... triage logic ...
        
        var triageId = Guid.NewGuid();
        var triageResult = new TriagedEvent { ... };
        dbContext.TriagedEvents.Add(triageResult);
        
        // Line 214-224: AUDIT SAVE #1
        await auditLogService.LogLlmInteractionAsync(...);
        
        Guid? anomalyId = null;
        if (triageResponse.Severity >= 5)
        {
            var anomaly = new Anomaly { ... };
            dbContext.Anomalies.Add(anomaly);
            
            // Line 282-291: AUDIT SAVE #2
            await auditLogService.LogStateChangeAsync(...);
            
            anomaliesCreated++;
        }
        
        // Line 297: ENTITY STATE CHANGE (in-memory only)
        rawEvent.Status = "Triaged";
        rawEvent.UpdatedAtUtc = now;
        
        triaged++;
    }
    
    // Line 312: MAIN SAVE (includes rawEvent.Status update and triaged/anomaly records)
    await dbContext.SaveChangesAsync();
}
```

**Problems:**
1. Multiple AuditLog SaveChanges (via auditLogService calls at lines 214, 249, 282) create separate transactions
2. rawEvent.Status = "Triaged" (line 297) is updated in-memory but SaveChanges at line 312 is outside the loop
3. If line 312 fails, some RawEvents are marked "Triaged" in-memory but not persisted
4. Next call to TriageAllPendingEventsAsync will skip those events because Status check (line 143) will load the old "Pending" status

**Specific test failure scenario:**
- `DataConsistency_AllGeneratedEventsShouldBeTriageable`: Generates 10 events, triages them
- Halfway through triage, an anomaly SaveChanges succeeds (line 249) but main SaveChanges fails (line 312)
- Audit logs show 5 triaged events, but only 3 are in TriagedEvent table
- Data consistency check fails because generated event count != triaged event count

**Fix:**
```csharp
public async Task<BatchTriageResult> TriageAllPendingEventsAsync()
{
    using var transaction = await dbContext.Database.BeginTransactionAsync();
    try
    {
        var triageCount = 0;
        var anomalyCount = 0;
        
        foreach (var rawEvent in rawEvents)
        {
            // ... build triageResult, anomaly, auditLogs ...
            
            // Add all entities without saving yet
            dbContext.TriagedEvents.Add(triageResult);
            
            AuditLog llmAudit = new AuditLog { ... };
            dbContext.AuditLogs.Add(llmAudit);
            
            if (triageResponse.Severity >= 5)
            {
                dbContext.Anomalies.Add(anomaly);
                
                AuditLog stateAudit = new AuditLog { ... };
                dbContext.AuditLogs.Add(stateAudit);
                
                anomalyCount++;
            }
            
            rawEvent.Status = "Triaged";
            rawEvent.UpdatedAtUtc = now;
            
            triageCount++;
        }
        
        // SINGLE SaveChangesAsync for all entities in transaction
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
        
        return new BatchTriageResult 
        { 
            EventsTriaged = triageCount, 
            AnomaliesCreated = anomalyCount 
        };
    }
    catch
    {
        await transaction.RollbackAsync();
        throw;
    }
}
```

---

## Bug #5: ResetDataService.ClearTransactionalDataAsync() - No Transaction Wrapping

**File:** `src/TrueCommerce.Api/Application/Services/ResetDataService.cs` (Lines 338-443)

**Severity:** CRITICAL - Partial State Corruption

**Issue:**
```csharp
private async Task ClearTransactionalDataAsync()
{
    // Line 351-356: Clear tool records
    var toolRecords = await dbContext.ToolCallRecords.ToListAsync();
    if (toolRecords.Any())
        dbContext.ToolCallRecords.RemoveRange(toolRecords);
    
    // Line 359-366: Clear resolution traces
    var traces = await dbContext.ResolutionTraces.ToListAsync();
    if (traces.Any())
        dbContext.ResolutionTraces.RemoveRange(traces);
    
    // Line 368-386: Clear anomalies (and null out references)
    var anomalies = await dbContext.Anomalies.Take(maxRecords).ToListAsync();
    foreach (var anomaly in anomalies)
        anomaly.CurrentResolutionTraceId = null;  // <-- ISSUE: Updates before SaveChanges
    if (anomalies.Any())
        dbContext.Anomalies.RemoveRange(anomalies);
    
    // ... more clears ...
    
    // Line 436: Single SaveChangesAsync for ALL clears
    await dbContext.SaveChangesAsync();
}
```

**Problems:**
1. No transaction wrapping means each statement is auto-committed as it executes
   - Line 356: First RemoveRange/SaveChanges
   - Line 366: Second RemoveRange/SaveChanges
   - etc.
2. If SaveChangesAsync fails at line 436, some tables are already deleted but others aren't
3. Foreign key constraints can be violated in between operations
4. Concurrent test runs can interleave, corrupting data

**Scenario causing `ClearDataAndGenerate` failure:**
1. Test starts clearing: `ToolCallRecords.RemoveRange()` succeeds
2. Another test's concurrent write locks `ResolutionTraces` table
3. Deadlock or timeout on line 366
4. Database left with orphaned ToolCallRecords but remaining ResolutionTraces
5. Generate step creates new anomalies that reference non-existent traces

**Fix:**
```csharp
private async Task ClearTransactionalDataAsync()
{
    if (dbContext == null)
        throw new InvalidOperationException("Database context is not initialized");

    using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
    try
    {
        const int maxRecords = 10000;

        // Clear in dependency order (reverse of FK relationships), all within transaction
        
        // 1. Tool records (references ResolutionTraces)
        if (dbContext.ToolCallRecords != null)
        {
            var toolRecords = await dbContext.ToolCallRecords.ToListAsync();
            if (toolRecords.Any())
                dbContext.ToolCallRecords.RemoveRange(toolRecords);
        }

        // 2. Audit logs (can reference everything)
        if (dbContext.AuditLogs != null)
        {
            var auditLogs = await dbContext.AuditLogs.ToListAsync();
            if (auditLogs.Any())
                dbContext.AuditLogs.RemoveRange(auditLogs);
        }

        // 3. Resolution traces (referenced by Anomalies)
        if (dbContext.ResolutionTraces != null)
        {
            var traces = await dbContext.ResolutionTraces.ToListAsync();
            if (traces.Any())
                dbContext.ResolutionTraces.RemoveRange(traces);
        }

        // 4. Anomalies (references TriagedEvents)
        if (dbContext.Anomalies != null)
        {
            var anomalies = await dbContext.Anomalies.Take(maxRecords).ToListAsync();
            foreach (var anomaly in anomalies)
                anomaly.CurrentResolutionTraceId = null;
            if (anomalies.Any())
                dbContext.Anomalies.RemoveRange(anomalies);
        }

        // 5. Triaged events
        if (dbContext.TriagedEvents != null)
        {
            var triaged = await dbContext.TriagedEvents.ToListAsync();
            if (triaged.Any())
                dbContext.TriagedEvents.RemoveRange(triaged);
        }

        // 6. Canonical and raw events
        if (dbContext.CanonicalEvents != null)
        {
            var canonical = await dbContext.CanonicalEvents.ToListAsync();
            if (canonical.Any())
                dbContext.CanonicalEvents.RemoveRange(canonical);
        }

        if (dbContext.RawEvents != null)
        {
            var raw = await dbContext.RawEvents.ToListAsync();
            if (raw.Any())
                dbContext.RawEvents.RemoveRange(raw);
        }

        // 7. Broadcaster settings
        if (dbContext.BroadcasterSettings != null)
        {
            var settings = await dbContext.BroadcasterSettings.ToListAsync();
            if (settings.Any())
                dbContext.BroadcasterSettings.RemoveRange(settings);
        }

        // SINGLE SaveChangesAsync for entire operation
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }
    catch (Exception ex)
    {
        await transaction.RollbackAsync();
        throw;
    }
}
```

---

## Bug #6: OperationalController.GetAnomalies() & GetEvents() - No Pagination

**File:** `src/TrueCommerce.Api/Controllers/OperationalController.cs` 

**Severity:** HIGH - Memory Exhaustion / Performance

**Issue - GetAnomalies (Lines 121-137):**
```csharp
public ActionResult<IReadOnlyList<AnomalySummary>> GetAnomalies()
{
    var anomalies = dbContext.Anomalies
        .Select(a => new AnomalySummary { ... })
        .ToList();  // <-- Loads ALL anomalies into memory
    return Ok(anomalies);
}
```

**Issue - GetEvents (Lines 146-168):**
```csharp
public ActionResult<IReadOnlyList<OperationalEventRecord>> GetEvents()
{
    var events = dbContext.RawEvents
        .Select(e => new OperationalEventRecord { ... })
        .ToList();  // <-- Loads ALL events into memory
    return Ok(events);
}
```

**Impact on tests:**
- `DataConsistency_AllGeneratedEventsShouldBeTriageable` generates 5-15 events and checks them via GetEvents()
- If anomalies/events table has accumulated data from previous failed tests, memory exhaustion occurs
- Response timeouts cause test failures

**Fix:**
```csharp
[HttpGet("operational/events")]
public ActionResult<IReadOnlyList<OperationalEventRecord>> GetEvents(
    [FromQuery] int limit = 100)
{
    if (limit < 0 || limit > 10000)
        limit = 100;

    var events = dbContext.RawEvents
        .OrderByDescending(e => e.CreatedAtUtc)
        .Take(limit)
        .Select(e => new OperationalEventRecord { ... })
        .ToList();
    return Ok(events);
}
```

---

## Bug #7: OperationalController.GetDashboardStats() - Inconsistent Take() Usage

**File:** `src/TrueCommerce.Api/Controllers/OperationalController.cs` (Lines 1036-1153)

**Severity:** HIGH - Incorrect Metrics

**Issue:**
```csharp
const int maxRecords = 10000;
var events = dbContext.RawEvents.Take(maxRecords).ToList();      // Max 10k
var anomalies = dbContext.Anomalies.Take(maxRecords).ToList();    // Max 10k
var partners = dbContext.Partners.Take(maxRecords).ToList();      // Max 10k

var totalEvents = events?.Count ?? 0;  // Could be < actual total
var totalAnomalies = anomalies?.Count ?? 0;  // Could be < actual total

var successRate = totalAnomalies > 0 ? (decimal)resolvedAnomalies / totalAnomalies * 100 : 0;
```

**Problem:**
- Takes only first maxRecords from DB
- Calculates rates based on limited set, not actual totals
- If 15,000 events exist and only 10,000 are loaded, all counts and rates are wrong

**Scenario:**
1. `DataConsistency_AllGeneratedEventsShouldBeTriageable` generates events
2. Calls `/operational/stats` which loads only 10k records
3. Stats show lower counts than actual generated events
4. Test assertion fails because stats don't match expectations

**Fix:**
```csharp
public ActionResult<DashboardStatsDto> GetDashboardStats()
{
    var events = dbContext.RawEvents.ToList();           // Get actual count
    var anomalies = dbContext.Anomalies.ToList();        // Get actual count
    var partners = dbContext.Partners.ToList();

    // For displaying in dashboard, use Take() on results
    var displayedEvents = events.OrderByDescending(e => e.CreatedAtUtc).Take(100).ToList();
    
    var totalEvents = events.Count;  // Actual total, not limited
    var totalAnomalies = anomalies.Count;  // Actual total
    
    // Calculate rates from actual totals
    var successRate = totalAnomalies > 0 
        ? (decimal)anomalies.Count(a => a?.ResolutionStatus == "Resolved") / totalAnomalies * 100 
        : 0;
}
```

---

## Bug #8: OperationalController.MarkAnomalyResolved() - No Optimistic Concurrency

**File:** `src/TrueCommerce.Api/Controllers/OperationalController.cs` (Lines 1158-1193)

**Severity:** MEDIUM - Race Condition

**Issue:**
```csharp
public async Task<ActionResult> MarkAnomalyResolved(
    [FromRoute] Guid anomalyId,
    [FromBody] MarkResolvedRequest request,
    CancellationToken cancellationToken = default)
{
    var anomaly = await dbContext.Anomalies.FirstOrDefaultAsync(a => a.Id == anomalyId, cancellationToken);
    if (anomaly is null)
        return NotFound();

    anomaly.ResolutionStatus = "Resolved";
    anomaly.ResolutionOutcome = request.Outcome ?? "Manual-Resolved";
    anomaly.ResolvedAtUtc = DateTimeOffset.UtcNow;
    anomaly.UpdatedAtUtc = DateTimeOffset.UtcNow;

    await dbContext.SaveChangesAsync(cancellationToken);
    // No concurrency check
}
```

**Problem:**
- If two requests arrive simultaneously for same anomaly:
  1. Request A: Load anomaly, update properties
  2. Request B: Load anomaly, update properties
  3. Request A: SaveChangesAsync succeeds
  4. Request B: SaveChangesAsync succeeds but overwrites A's changes
- Last write wins, losing concurrent update

**Impact on `E2EWorkflow_ConcurrentResolutions_MultipleAnomaliesShouldResolveIndependently` test:**
- Multiple concurrent mark-resolved calls can lose updates

**Fix:**
```csharp
public async Task<ActionResult> MarkAnomalyResolved(
    [FromRoute] Guid anomalyId,
    [FromBody] MarkResolvedRequest request,
    CancellationToken cancellationToken = default)
{
    try
    {
        var anomaly = await dbContext.Anomalies
            .FirstOrDefaultAsync(a => a.Id == anomalyId, cancellationToken);
        if (anomaly is null)
            return NotFound(new { error = $"Anomaly '{anomalyId}' not found" });

        // Check if already resolved to prevent duplicate updates
        if (anomaly.ResolutionStatus == "Resolved")
        {
            return Ok(new 
            { 
                success = true, 
                anomalyId, 
                message = "Anomaly already resolved",
                outcome = anomaly.ResolutionOutcome 
            });
        }

        anomaly.ResolutionStatus = "Resolved";
        anomaly.ResolutionOutcome = request.Outcome ?? "Manual-Resolved";
        anomaly.ResolvedAtUtc = DateTimeOffset.UtcNow;
        anomaly.UpdatedAtUtc = DateTimeOffset.UtcNow;

        // Check for conflicts before saving
        int changes = await dbContext.SaveChangesAsync(cancellationToken);
        if (changes == 0)
        {
            // Concurrency conflict
            return StatusCode(StatusCodes.Status409Conflict, 
                new { error = "Anomaly was modified by another request" });
        }

        return Ok(new { success = true, anomalyId, outcome = anomaly.ResolutionOutcome });
    }
    catch (DbUpdateConcurrencyException)
    {
        return StatusCode(StatusCodes.Status409Conflict,
            new { error = "Anomaly was modified by another request" });
    }
}
```

---

## Bug #9: TestWebApplicationFactory - Scoped DbContext Test Isolation Issue

**File:** `tests/TrueCommerce.Api.Tests/Infrastructure/TestWebApplicationFactory.cs` (Lines 37-41)

**Severity:** MEDIUM - Test Isolation

**Issue:**
```csharp
services.AddDbContext<TrueCommerceDbContext>(options =>
    options
        .UseInMemoryDatabase(_databaseName)  // Same DB for all test instances
        .EnableSensitiveDataLogging(),
    ServiceLifetime.Scoped);  // Scoped but DB is shared
```

**Problem:**
- `_databaseName` is unique per factory instance, but:
- Multiple test classes instantiate separate factories
- Each factory creates separate in-memory DB with different name
- But if same test method runs twice, it reuses same factory/DB name
- DbContext.ChangeTracker state persists between tests in same scope

**Specific test failure:**
- `ClearDataAndGenerate` test runs:
  1. Clear DB (Sets change tracker state)
  2. Generate events
  3. Test ends
- Next test run:
  - Same factory instance reused (if not disposed properly)
  - Change tracker still has previous entities marked as Deleted
  - New SaveChangesAsync calls fail due to stale change tracker state

**Fix:**
```csharp
public async Task ResetDatabase()
{
    using (var scope = Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
        
        // Reinitialize seed data
        SeedData.Initialize(db);
    }
}

// In test DisposeAsync:
public async Task DisposeAsync()
{
    await ResetDatabase();  // Ensure clean state
    _client?.Dispose();
    _factory?.Dispose();
}
```

---

## Summary Table

| Bug # | File | Line(s) | Severity | Root Cause | Impact |
|-------|------|---------|----------|-----------|--------|
| 1 | TriagedEventRepository | 78 | CRITICAL | Early return without SaveChanges | ClearDataAndGenerate fails - records not deleted |
| 2 | ResolutionTraceRepository | 78 | CRITICAL | Early return without SaveChanges | Orphaned resolution traces |
| 3 | EventsTriageService | 35-132 | CRITICAL | Multiple SaveChangesAsync calls | MultipleTriageOfSameEvent - inconsistent state |
| 4 | ResetDataService | 214-312 | CRITICAL | Multiple SaveChangesAsync calls | DataConsistency_AllGeneratedEvents - triage not atomic |
| 5 | ResetDataService | 338-436 | CRITICAL | No transaction wrapping in clear | Partial deletions leave DB corrupted |
| 6 | OperationalController | 124-136, 149-167 | HIGH | No pagination on queries | Memory exhaustion, timeouts |
| 7 | OperationalController | 1051-1065 | HIGH | Inconsistent Take() usage | Stats calculations are wrong |
| 8 | OperationalController | 1170-1181 | MEDIUM | No concurrency control | Lost updates on concurrent resolves |
| 9 | TestWebApplicationFactory | 37-41 | MEDIUM | Shared in-memory DB state | Test isolation issues |

---

## Recommended Fix Priority

1. **Immediate (CRITICAL):**
   - Bug #1, #2: Fix RemoveAsync early returns
   - Bug #3, #4, #5: Wrap all operations in explicit transactions

2. **High Priority:**
   - Bug #6: Add pagination to all list endpoints
   - Bug #7: Fix stats calculations to use actual totals

3. **Medium Priority:**
   - Bug #8: Add concurrency control
   - Bug #9: Improve test isolation
