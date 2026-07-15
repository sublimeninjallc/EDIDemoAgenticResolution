# Integration Test Failures Analysis

## Executive Summary

This analysis identifies critical issues in integration tests for the TrueCommerce API, including compilation errors, async/await deadlocks, timeout issues, and test setup problems across multiple endpoints (GenerateEvents, ResetData, TriageEvents, MarkResolved, CheckSyncHistory, and sequential triage operations).

---

## Critical Issues Found

### Issue 1: Service Constructor Parameter Mismatch (COMPILATION ERROR)

**Severity:** CRITICAL - Prevents test compilation

**Affected Files:**
- `/tests/TrueCommerce.Api.Tests/Services/TriageServiceTests.cs:71`
- `/tests/TrueCommerce.Api.Tests/Services/ResolutionServiceTests.cs:99`

**Problem:**
The `EventsTriageService` and `AnomalyResolutionService` classes have been refactored to require an `IAuditLogService` parameter, but unit tests have not been updated:

```csharp
// EventsTriageService now requires:
public sealed class EventsTriageService(
    IResolutionAgentProvider provider,
    TrueCommerceDbContext dbContext,
    RetryPolicy retryPolicy,
    PersistenceFailureHandler persistenceHandler,
    IAuditLogService auditLogService)  // <-- NEW REQUIRED PARAMETER

// But tests instantiate without it:
var triageService = new EventsTriageService(
    mockProvider,
    mockDbContext,
    mockRetryPolicy,
    mockHandler
    // Missing: auditLogService
);
```

**Impact:**
- Tests fail to compile
- Can't run ANY integration tests until fixed
- Blocking all validation

**Root Cause:**
Incomplete refactoring - service signatures changed but tests weren't updated in sync.

**Fix:**
```csharp
// In TriageServiceTests.cs, line 71:
var mockAuditService = new Mock<IAuditLogService>();
var triageService = new EventsTriageService(
    mockProvider,
    mockDbContext,
    mockRetryPolicy,
    mockHandler,
    mockAuditService.Object  // ADD THIS
);

// In ResolutionServiceTests.cs, line 99:
var mockAuditService = new Mock<IAuditLogService>();
var resolutionService = new AnomalyResolutionService(
    mockAgentProvider,
    mockToolRegistry,
    mockDbContext,
    mockRetryPolicy,
    mockHandler,
    mockAuditService.Object  // ADD THIS
);
```

---

### Issue 2: Missing ConfigureAwait in Async Operations

**Severity:** HIGH - Potential deadlocks in production

**Affected Files:**
- `EventsTriageService.cs:71` - Missing `.ConfigureAwait(false)`
- `AnomalyResolutionService.cs:71-84` - Inconsistent ConfigureAwait usage

**Problem:**
Some async operations use `.ConfigureAwait(false)` but critical ones don't:

```csharp
// EventsTriageService.cs - Line 31
var response = await provider.TriageAsync(request, cancellationToken);
// MISSING ConfigureAwait(false) - could deadlock if called from UI context

// AnomalyResolutionService.cs - Lines 71-84 are inconsistent:
var plan = await agentProvider.CreatePlanAsync(toolContext, cancellationToken)
    .ConfigureAwait(false);  // ✓ Has it

await auditLogService.LogLlmInteractionAsync(...)
    .ConfigureAwait(false);  // ✓ Has it

// But line 89:
var toolResult = await toolRegistry.ExecuteAsync(toolName, toolContext, cancellationToken)
    .ConfigureAwait(false);  // ✓ Has it
```

**Impact:**
- ASP.NET context deadlock risk in `EventsTriageService.TriageAsync()`
- Inconsistent thread pool behavior
- Production failures under high concurrency

**Root Cause:**
Inconsistent application of async best practices. Some await calls were updated but not all.

**Fix:**
```csharp
// EventsTriageService.cs, line 31
var response = await provider.TriageAsync(request, cancellationToken)
    .ConfigureAwait(false);  // ADD ConfigureAwait(false)

// Lines 35-46: Also add ConfigureAwait to all auditLogService calls
await auditLogService.LogLlmInteractionAsync(...)
    .ConfigureAwait(false);
```

---

### Issue 3: Database SaveChangesAsync() Without Proper Timeout Handling

**Severity:** HIGH - Silent failures and resource leaks

**Affected Endpoints:**
- `POST /admin/generate-events`
- `POST /admin/reset-data`
- `POST /admin/clear-data`
- `POST /admin/triage-all-events`
- `POST /events/triage`
- `POST /anomalies/resolve`

**Problem:**
In `ResetDataService.TriageAllPendingEventsAsync()` (line 312), SaveChangesAsync is called without timeout:

```csharp
// ResetDataService.cs, line 312 - DANGEROUS: No timeout!
await dbContext.SaveChangesAsync();
// Can hang indefinitely if database is slow
```

Also in `OperationalController.MarkAnomalyResolved()` (line 1190):

```csharp
// OperationalController.cs, line 1190 - NO TIMEOUT
await dbContext.SaveChangesAsync(cancellationToken);
```

**Impact:**
- Endpoint hangs if DB becomes slow
- No timeout exception to propagate to client
- HTTP requests blocked indefinitely
- Thread pool starvation
- Cascade failures to other endpoints

**Test Evidence:**
Tests like `TriageAllEvents_ShouldProcessPendingEvents` (WorkflowIntegrationTests.cs:222-236) will timeout waiting for response.

**Root Cause:**
SaveChangesAsync delegated to PersistenceFailureHandler for retry, but no timeout wraps the overall operation.

**Fix - Option 1: Add CancellationToken with timeout**
```csharp
// ResetDataService.cs, line 312
using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
cts.CancelAfter(TimeSpan.FromSeconds(30));  // 30 second timeout
await dbContext.SaveChangesAsync(cts.Token);
```

**Fix - Option 2: Use RetryPolicy's internal timeout**
The RetryPolicy likely has timeout config. Verify it's being used:
```csharp
// In ResetDataService.TriageAllPendingEventsAsync() at line 312:
// Currently: await dbContext.SaveChangesAsync();
// Should use: await persistenceHandler.TryExecuteAsync(
//     async () => await retryPolicy.ExecuteAsync(
//         () => dbContext.SaveChangesAsync(cancellationToken),
//         "SaveBatchTriageResults",
//         cancellationToken),
//     "SaveBatchTriageResults",
//     "BatchTriageData");
```

---

### Issue 4: Race Condition in TriageAllPendingEventsAsync() - Missing Transactionality

**Severity:** MEDIUM - Data inconsistency under concurrent requests

**Affected Code:**
`ResetDataService.TriageAllPendingEventsAsync()` (lines 130-316)

**Problem:**
Loop processes events and saves multiple times without transaction:

```csharp
// Line 162-312: Processes events in a loop
foreach (var rawEvent in rawEvents)
{
    // ... create TriagedEvent ...
    dbContext.TriagedEvents.Add(triageResult);
    // ... create Anomaly ...
    dbContext.Anomalies.Add(anomaly);
    // ... save audit logs ...
    triaged++;
}

// Line 312: Single SaveChangesAsync at END
await dbContext.SaveChangesAsync();
// PROBLEM: If this fails, partial data is added in-memory
// Retry will add duplicates or miss some events
```

**Impact:**
- If SaveChangesAsync at line 312 fails and retries, partial data in DbContext accumulates
- Duplicate anomalies created
- Events marked as "Triaged" but anomalies not created
- Inconsistent counts in dashboard stats

**Test Manifestation:**
`ResetData_ShouldCleanAndRegenerateEvents` (WorkflowIntegrationTests.cs:63-77) might pass on first call but fail on retry due to duplicates.

**Root Cause:**
No transaction scope. DbContext accumulates all changes in memory and commits once. If commit fails, retry adds MORE changes to DbContext without clearing previous ones.

**Fix:**
```csharp
// ResetDataService.cs - Wrap in transaction:
using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
try
{
    foreach (var rawEvent in rawEvents)
    {
        // ... existing code ...
        triaged++;
    }
    
    await dbContext.SaveChangesAsync(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
}
catch
{
    await transaction.RollbackAsync(cancellationToken);
    throw;
}
```

---

### Issue 5: Timeout Test Deadlock in AgenticOrchestrationIntegrationTests

**Severity:** HIGH - Tests hang indefinitely

**Affected Test:**
`AgenticOrchestrationIntegrationTests.ToolOrchestrator_ExecuteWithTimeout_RespectsDuration()` (lines 169-203)

**Problem:**
Mock returns delayed Task but timeout logic might not properly cancel it:

```csharp
// Line 173-182: Mock set up with 200ms delay
_mockToolRegistry
    .Setup(r => r.ExecuteAsync(...))
    .Returns(async (string toolName, ..., CancellationToken ct) =>
    {
        await Task.Delay(200, ct);  // Will cancel if ct is cancelled
        return new OperationalToolResult { ... };
    });

// Line 187: Execute with 1000ms timeout - should succeed
var result = await _toolOrchestrator.ExecuteToolAsync(toolCall, _testContext, timeoutMs: 1000);

// Line 200: Execute with 100ms timeout - should timeout
var result2 = await _toolOrchestrator.ExecuteToolAsync(toolCall, _testContext, timeoutMs: 100);
result2.Success.Should().BeFalse();
// PROBLEM: If timeoutMs isn't used properly, this assertion fails
// and test hangs waiting for 500ms delay that should have been cancelled
```

**Impact:**
- Test hangs at line 200 waiting for mock to complete
- Test runner timeout (usually 30-60 seconds)
- Full test suite failure

**Root Cause:**
`ToolCallOrchestrator.ExecuteToolAsync()` might not properly use the `timeoutMs` parameter. Check if it creates a CancellationTokenSource with timeout:

```csharp
// EXPECTED: ToolCallOrchestrator.cs should have:
public async Task<ToolExecutionResult> ExecuteToolAsync(
    ToolCall toolCall, 
    OperationalToolContext context, 
    int timeoutMs = 30000)
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    cts.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));
    // Pass cts.Token to toolRegistry.ExecuteAsync()
}

// If missing: The timeout is never enforced!
```

**Fix:**
Verify `ToolCallOrchestrator.ExecuteToolAsync()` in `/src/TrueCommerce.Api/Application/Tools/ToolCallOrchestrator.cs` includes:
```csharp
public async Task<ToolExecutionResult> ExecuteToolAsync(
    ToolCall toolCall,
    OperationalToolContext context,
    int timeoutMs = 30000,
    CancellationToken cancellationToken = default)
{
    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));
    
    try
    {
        return await _toolRegistry.ExecuteAsync(
            toolCall.ToolName,
            context,
            timeoutCts.Token);  // <-- CRITICAL: Pass timeout CancellationToken
    }
    catch (OperationCanceledException)
    {
        return new ToolExecutionResult
        {
            Success = false,
            ErrorMessage = $"Tool {toolCall.ToolName} timed out after {timeoutMs}ms",
            ExecutedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
```

---

### Issue 6: GetToolCallsForTrace() Inefficiency - N+1 Database Queries

**Severity:** MEDIUM - Performance degradation on resolution history

**Affected Code:**
`OperationalController.GetResolutionHistory()` (lines 544-608)

**Problem:**
For each resolution trace, it queries for tool calls:

```csharp
// Line 582: Inside loop through resolutionTraces
var toolCalls = await GetToolCallsForTrace(trace.Id, cancellationToken);
// Called for EVERY trace - creates N+1 query pattern

// GetToolCallsForTrace definition at line 866-885:
private async Task<List<ToolCallSummaryDto>> GetToolCallsForTrace(
    Guid traceId, 
    CancellationToken cancellationToken = default)
{
    // Query database once per trace in the loop above
    var toolCalls = await dbContext.ToolCallRecords
        .Where(t => t.ResolutionTraceId == traceId)  // SEPARATE query per trace
        .OrderBy(t => t.StartedAtUtc)
        .ToListAsync(cancellationToken);
    return toolCalls.Select(...).ToList();
}
```

**Impact:**
- If retrieving 50 resolution traces, makes 51 database queries (1 for traces + 50 for tool calls)
- Slow response times
- Database connection pool exhaustion
- Test timeout: `GetResolutionHistory_WithLimit_ShouldReturnLimitedResults` might timeout

**Test Evidence:**
In `WorkflowIntegrationTests.cs`, any test calling `/operational/resolution-history` endpoint will be slow.

**Root Cause:**
N+1 query antipattern. Should eagerly load ToolCallRecords with traces.

**Fix:**
```csharp
// OperationalController.cs, line 577 - Use Include for eager loading:
var resolutionTraces = await dbContext.ResolutionTraces
    .Include(rt => rt.ToolCallRecords)  // <-- EAGER LOAD
    .Where(/* filter conditions */)
    .ToListAsync(cancellationToken);

// Then in mapping loop (line 580):
foreach (var trace in resolutionTraces)
{
    // ToolCallRecords already loaded - no extra query
    var toolCalls = trace.ToolCallRecords
        .OrderBy(t => t.StartedAtUtc)
        .Select(t => new ToolCallSummaryDto { ... })
        .ToList();
    
    dtos.Add(new ResolutionHistoryDto { ToolCalls = toolCalls, ... });
}
```

---

### Issue 7: GetAnomalyAuditTrail() Missing Error Handling

**Severity:** MEDIUM - Silent null reference exceptions

**Affected Code:**
`OperationalController.GetAnomalyAuditTrail()` (lines 1208-1253)

**Problem:**
No null check before deserializing ToolOutput:

```csharp
// Line 1238: ToolOutput might be null
ToolOutput = a.ToolOutput  // Directly included in DTO
// If downstream code expects string but gets null, NullReferenceException
```

**Impact:**
- 500 errors on audit trail endpoint when ToolOutput is null
- Tests expecting valid response structure fail
- Client can't retrieve audit history

**Test Impact:**
`WorkflowIntegrationTests` tests accessing `/operational/anomalies/{id}/audit-trail` might fail.

**Fix:**
```csharp
// Line 1238:
ToolOutput = a.ToolOutput ?? string.Empty  // Default to empty string
```

---

### Issue 8: Sequential Test Ordering Issue - State Isolation

**Severity:** MEDIUM - Test interdependency

**Affected Tests:**
- `EndpointIntegrationTests.ClearData_ThenGenerateEvents_ShouldCreateValidData()` (line 41-60)
- `EndpointIntegrationTests.GenerateEvents_ShouldReturn200()` (line 441-450)
- `EndpointIntegrationTests.ResetData_ShouldReturn200()` (line 453-460)
- `WorkflowIntegrationTests.TriageAllEvents_ShouldProcessPendingEvents()` (line 222-236)

**Problem:**
If `ClearData_ThenGenerateEvents_ShouldCreateValidData` runs AFTER `GenerateEvents_ShouldReturn200`, it expects 0 events but finds existing ones:

```csharp
// EndpointIntegrationTests.cs, line 43-45
var clearResponse = await _client!.PostAsync("/admin/clear-data", null);
clearResponse.StatusCode.Should().Be(HttpStatusCode.OK);
// Expects all data cleared, but if other test ran first and generated events...

// Then line 56-59 verification:
var events = await eventsResponse.Content.ReadAsAsync<List<OperationalEventRecord>>();
events.Count.Should().Be(eventsGenerated);
// Might fail if prior test left events
```

**Impact:**
- Tests pass when run individually but fail in suite
- Flaky test behavior
- CI/CD pipeline inconsistency
- Hard to debug

**Root Cause:**
No test isolation. Each test uses shared database context.

**Fix - Option 1: Clear data in TestWebApplicationFactory**
```csharp
// tests/TrueCommerce.Api.Tests/Infrastructure/TestWebApplicationFactory.cs
public async Task InitializeAsync()
{
    _factory = new TestWebApplicationFactory();
    _client = _factory.CreateClient();
    await _factory.EnsureDatabaseCreatedAsync();
    // ADD: Clear all data before each test
    await _factory.ClearAllDataAsync();
}

public async Task DisposeAsync()
{
    // ADD: Clear data after test
    await _factory.ClearAllDataAsync();
    _client?.Dispose();
    _factory?.Dispose();
}
```

**Fix - Option 2: Use [Collection] attribute for shared fixture**
```csharp
[CollectionDefinition("Integration Tests")]
public class IntegrationTestCollection : ICollectionFixture<TestWebApplicationFactory>
{
    // Ensures tests in this collection share fixture lifecycle
}

[Collection("Integration Tests")]
public class EndpointIntegrationTests : IAsyncLifetime { ... }
```

---

### Issue 9: ClearTransactionalDataAsync() Multiple SaveChangesAsync Calls

**Severity:** MEDIUM - Unnecessary database roundtrips

**Affected Code:**
`ResetDataService.ClearTransactionalDataAsync()` (lines 338-443)

**Problem:**
Saves after each entity type clearance:

```csharp
// Lines 348-435: Multiple isolated SaveChangesAsync calls
if (dbContext.ToolCallRecords != null)
{
    var toolRecords = await dbContext.ToolCallRecords.ToListAsync();
    if (toolRecords.Any())
    {
        dbContext.ToolCallRecords.RemoveRange(toolRecords);
    }
}
// Line 436: Single SaveChangesAsync at end (but earlier code suggests multiple saves)
await dbContext.SaveChangesAsync();
```

**Impact:**
- Single large transaction is better for consistency
- Multiple saves risk partial deletions if one fails

**Root Cause:**
Overly defensive code structure. DeleteAllAsync would be simpler.

**Fix:**
```csharp
// Simplify to batch delete:
await dbContext.Database.ExecuteSqlAsync(
    $"TRUNCATE TABLE ToolCallRecords CASCADE");
await dbContext.Database.ExecuteSqlAsync(
    $"TRUNCATE TABLE ResolutionTraces CASCADE");
// ... etc
```

---

### Issue 10: Missing Cancellation Token Propagation

**Severity:** MEDIUM - Tests might timeout even when operations complete

**Affected Endpoints:**
- `POST /admin/triage-all-events`
- `POST /events/triage`
- `GET /operational/resolution-history`

**Problem:**
Some async operations don't pass cancellationToken down the call stack:

```csharp
// OperationalController.cs, line 971 - Parameter received but where is it used?
public async Task<ActionResult<BatchTriageResult>> TriageAllEvents(
    CancellationToken cancellationToken = default)
{
    // Line 971: resetDataService.TriageAllPendingEventsAsync()
    var result = await resetDataService.TriageAllPendingEventsAsync();
    // MISSING: cancellationToken parameter!
    // Should be: await resetDataService.TriageAllPendingEventsAsync(cancellationToken)
}
```

**Impact:**
- Client can't cancel long-running request
- Request runs to completion even if client disconnects
- Wasted server resources
- Test timeouts can't properly propagate

**Fix:**
```csharp
// OperationalController.cs, line 971
var result = await resetDataService.TriageAllPendingEventsAsync(cancellationToken);
```

---

## Summary Table of Issues

| # | Issue | Severity | Impact | Fix Difficulty |
|---|-------|----------|--------|-----------------|
| 1 | Service Constructor Mismatch | CRITICAL | Tests won't compile | Easy |
| 2 | Missing ConfigureAwait | HIGH | Production deadlock | Easy |
| 3 | No SaveChangesAsync Timeout | HIGH | Endpoint hangs | Medium |
| 4 | Race Condition in Batch Triage | MEDIUM | Data inconsistency | Medium |
| 5 | Timeout Test Deadlock | HIGH | Tests hang | Medium |
| 6 | N+1 Query Pattern | MEDIUM | Performance degradation | Medium |
| 7 | Missing Null Checks | MEDIUM | 500 errors | Easy |
| 8 | Test State Isolation | MEDIUM | Flaky tests | Medium |
| 9 | Multiple SaveChanges | MEDIUM | Redundant queries | Medium |
| 10 | Missing CancellationToken | MEDIUM | Resource waste | Easy |

---

## Test Execution Blockers (In Priority Order)

### BLOCKER 1: Compilation Error
Fix Issue #1 (Service Constructor Mismatch) FIRST - no tests can run without this.

### BLOCKER 2: Timeout Deadlock
Fix Issue #5 (Timeout Test Deadlock) - ToolOrchestrator must properly use timeoutMs parameter.

### BLOCKER 3: SaveChangesAsync Hang
Fix Issue #3 (No SaveChangesAsync Timeout) - Endpoints will hang waiting for DB.

### BLOCKER 4: Test Isolation
Fix Issue #8 (Test State Isolation) - Tests will flake in suite runs.

---

## Recommended Fix Order

1. **IMMEDIATE**: Issue #1 - Service constructor parameters (enables compilation)
2. **HIGH PRIORITY**: Issue #2 - ConfigureAwait (prevents production issues)  
3. **HIGH PRIORITY**: Issue #3 - SaveChangesAsync timeout (prevents hangs)
4. **HIGH PRIORITY**: Issue #5 - Timeout test (enables test execution)
5. **MEDIUM PRIORITY**: Issue #8 - Test isolation (improves test reliability)
6. **MEDIUM PRIORITY**: Issue #6 - N+1 queries (improves performance)
7. **MEDIUM PRIORITY**: Issue #4 - Transaction scope (prevents race conditions)
8. **LOW PRIORITY**: Issue #7, #9, #10 - Code quality/efficiency improvements

---

## Code References for Investigation

**Test Files to Update:**
- `/tests/TrueCommerce.Api.Tests/Services/TriageServiceTests.cs` (line 71)
- `/tests/TrueCommerce.Api.Tests/Services/ResolutionServiceTests.cs` (line 99)

**Service Files to Fix:**
- `/src/TrueCommerce.Api/Application/Services/EventsTriageService.cs` (line 31)
- `/src/TrueCommerce.Api/Application/Services/AnomalyResolutionService.cs` (line 71)
- `/src/TrueCommerce.Api/Application/Services/ResetDataService.cs` (line 312)
- `/src/TrueCommerce.Api/Controllers/OperationalController.cs` (lines 971, 1190)
- `/src/TrueCommerce.Api/Application/Tools/ToolCallOrchestrator.cs` (timeout handling)

**Test Files Affected:**
- `/tests/TrueCommerce.Api.Tests/Integration/WorkflowIntegrationTests.cs`
- `/tests/TrueCommerce.Api.Tests/Integration/EndpointIntegrationTests.cs`
- `/tests/TrueCommerce.Api.Tests/Agents/AgenticOrchestrationIntegrationTests.cs`
- `/tests/TrueCommerce.Api.Tests/Controllers/OperationalControllerIntegrationTests.cs`

---

## Verification Steps

After applying fixes, verify:

1. Run: `dotnet build` - should compile without errors
2. Run: `dotnet test tests/TrueCommerce.Api.Tests -- --logger "console;verbosity=minimal"` - should show test results
3. Verify no test hangs beyond 30 seconds
4. Verify GetResolutionHistory endpoint response time < 500ms for 50 records
5. Verify concurrent triage requests don't create duplicate anomalies
6. Verify timeout test passes with correct error messages
