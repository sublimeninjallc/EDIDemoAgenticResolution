# Code Review: ResolutionServiceTests.cs

## Summary
The ResolutionServiceTests demonstrate a reasonable structure but have several critical gaps in test isolation, mock configuration, assertion coverage, and database persistence verification that could lead to unreliable tests and incomplete behavior validation.

---

## CRITICAL ISSUES

### 1. TEST ISOLATION - Shared In-Memory Database (Line 32)
**Severity: HIGH**

```csharp
var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
    .UseInMemoryDatabase("resolutiontest")  // ❌ Same name for ALL tests
    .Options;
```

**Problem:**
- All test instances share the same in-memory database named "resolutiontest"
- EF Core creates one database per name; reusing the name means all tests share state
- If tests run in parallel or in quick succession, data from one test can leak into another
- No database cleanup between tests (only Dispose, which doesn't clear data)

**Impact:**
- Test isolation violations
- Non-deterministic test results depending on execution order
- Tests may pass/fail inconsistently based on what other tests executed

**Fix:**
```csharp
var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
    .UseInMemoryDatabase($"resolutiontest-{Guid.NewGuid()}")
    .Options;
```

---

### 2. INCOMPLETE MOCK CONFIGURATION - OperationalToolResult Missing ToolName (Lines 82, 148, 186)
**Severity: HIGH**

```csharp
_mockToolRegistry
    .Setup(r => r.ExecuteAsync(It.IsAny<string>(), ...))
    .ReturnsAsync(new OperationalToolResult { Status = ToolStatus.Succeeded });
    // ❌ Missing: ToolName, Summary properties
```

**Problem:**
- `OperationalToolResult` created without setting `ToolName` or `Summary`
- Service expects these properties (line 53): `toolsInvoked = toolResults.Select(result => result.ToolName).ToList()`
- Result: Response contains empty strings for tool names

**Impact:**
- Response contains invalid data (empty ToolNames in ToolsInvoked list)
- Doesn't reflect real behavior where tools return meaningful identifiers
- Tests don't catch that orchestration isn't actually tracking which tools ran

**Fix:**
```csharp
_mockToolRegistry
    .Setup(r => r.ExecuteAsync(It.IsAny<string>(), ...))
    .ReturnsAsync((string toolName, OperationalToolContext _, CancellationToken _) =>
        new OperationalToolResult 
        { 
            ToolName = toolName,  // ✅ Capture invoked tool name
            Status = ToolStatus.Succeeded,
            Summary = "Tool executed successfully"  // ✅ Add meaningful summary
        });
```

---

### 3. MOCK PROVIDER METADATA - Default-Initialized Empty Strings (Line 92, Service Lines 68-69)
**Severity: MEDIUM**

```csharp
var plan = new ResolutionPlan
{
    FinalStatus = ResolutionStatus.Resolved,
    ConfidentialityConfidence = 0.85m,
    Summary = "Resolved",
    ToolNames = new List<string> { "check_partner_health" },
    ProviderMetadata = new()  // ❌ All properties are empty strings
};
```

**Problem:**
- `ProviderMetadata` constructor initializes all properties to empty strings
- Service persists these to `ResolutionTrace` (lines 68-69) and response (lines 119-122)
- No test validates that ProviderMetadata is properly populated

**Impact:**
- Database records contain empty metadata
- Response returns empty ModelName, ProviderName, etc.
- Real behavior (which would include model info) isn't tested

**Fix:**
```csharp
ProviderMetadata = new()
{
    ProviderName = "AzureFoundry",
    ModelName = "gpt-5.4-mini",
    ModelVersion = "2026-03-17",
    PromptVersion = "1.0"
}
```

---

### 4. NO VERIFICATION OF DATABASE PERSISTENCE (Service Lines 76-98, 108)
**Severity: MEDIUM**

The service:
- Adds `ResolutionTrace` to database (line 76)
- Adds multiple `ToolCallRecord` entries (line 84)
- Updates existing `Anomaly` record (lines 103-105)
- Calls `SaveChanges()` (line 108)

**Problem:**
- Tests never verify these operations succeeded
- No assertion that `ResolutionTrace` or `ToolCallRecord` were saved
- No verification of `Anomaly` update

**Impact:**
- Tests pass even if SaveChanges() silently fails
- Database state changes are never validated
- Critical data persistence logic untested

**Fix Example:**
```csharp
var result = await _service.ResolveAsync(request);

// Verify persistence
var savedTrace = _dbContext.ResolutionTraces.FirstOrDefault(t => t.Id == result.TraceId);
savedTrace.Should().NotBeNull();
savedTrace.AnomalyId.Should().Be(anomaly.Id);

var toolRecords = _dbContext.ToolCallRecords
    .Where(t => t.ResolutionTraceId == result.TraceId)
    .ToList();
toolRecords.Should().HaveCount(1);
```

---

### 5. TOOL NAME VERIFICATION NOT SPECIFIC (Lines 153-155)
**Severity: MEDIUM**

```csharp
_mockToolRegistry.Verify(
    r => r.ExecuteAsync(It.IsAny<string>(), ...),
    Times.Exactly(3));
```

**Problem:**
- Uses `It.IsAny<string>()` for tool name - doesn't verify correct tools were called
- Plan specifies `["check_partner_health", "check_sync_history", "notify_partner_outreach"]`
- Test only verifies 3 calls happened, not WHICH tools

**Impact:**
- Doesn't catch if wrong tools are executed
- Doesn't catch if tools are executed out of order
- Tool orchestration logic not properly validated

**Fix:**
```csharp
// Verify specific tool names in order
_mockToolRegistry.Verify(
    r => r.ExecuteAsync("check_partner_health", It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()),
    Times.Once);
_mockToolRegistry.Verify(
    r => r.ExecuteAsync("check_sync_history", It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()),
    Times.Once);
_mockToolRegistry.Verify(
    r => r.ExecuteAsync("notify_partner_outreach", It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()),
    Times.Once);
```

---

## MAJOR ISSUES

### 6. WEAK ASSERTION IN ResponseContainsRequiredFields (Line 257-260)
**Severity: MEDIUM**

```csharp
result.FinalStatus.Should().NotBeNullOrEmpty();  // ❌ Doesn't verify it matches plan
result.Confidence.Should().BeGreaterThan(0);      // ❌ Doesn't verify plan value
result.ReasoningSummary.Should().NotBeNullOrEmpty();  // ❌ Doesn't verify plan summary
```

**Problem:**
- Assertions only check non-null/non-empty, not correctness
- Don't verify response fields match the plan values
- Don't verify response fields match database persistence

**Fix:**
```csharp
result.FinalStatus.Should().Be(plan.FinalStatus.ToString());
result.Confidence.Should().Be(plan.Confidence);
result.ReasoningSummary.Should().Be(plan.Summary);
result.TraceId.Should().NotBe(Guid.Empty);
```

---

### 7. NO VERIFICATION OF ActionsTaken AND ToolsInvoked (Service Line 52-53)
**Severity: MEDIUM**

**Problem:**
- Service builds `actionsTaken` from `toolResults.Select(result => result.Summary)`
- Tests create mock results with empty Summary
- No test verifies ActionsTaken or ToolsInvoked content matches what was executed

**Impact:**
- Response contains empty action/tool lists
- Data orchestration pipeline not validated

**Fix:**
- Configure mock results with meaningful Summary values
- Assert response ActionsTaken and ToolsInvoked match expected values

---

### 8. WhenToolFails Test - Incomplete Coverage (Lines 159-192)
**Severity: MEDIUM**

```csharp
_mockToolRegistry
    .SetupSequence(r => r.ExecuteAsync(It.IsAny<string>(), ...))
    .ReturnsAsync(new OperationalToolResult { Status = ToolStatus.Failed })
    .ReturnsAsync(new OperationalToolResult { Status = ToolStatus.Succeeded });

// ❌ Doesn't verify:
// 1. Which tool failed/succeeded
// 2. Service continued despite first failure
// 3. Correct handling of mixed success/failure
```

**Problem:**
- Test uses `SetupSequence` but doesn't verify order
- Uses `It.IsAny<string>()` so doesn't know which tool failed
- Doesn't verify service resilience behavior

**Impact:**
- Tool failure handling not properly tested
- Doesn't catch if service stops on first failure (despite this test name)

---

### 9. Theory Test - Incomplete Mock Setup (Lines 267-293)
**Severity: LOW-MEDIUM**

The Theory test parameterizes FinalStatus but:
- Only sets up provider mock once (line 286-288)
- Doesn't set up tool registry mock for ALL cases
- When Deferred or Blocked status with tools - tool execution mocks aren't configured

---

### 10. NO TEST FOR PROVIDER FAILURE SCENARIOS
**Severity: MEDIUM**

**Missing scenarios:**
- What if `agentProvider.CreatePlanAsync()` throws an exception?
- What if it returns null?
- What if it returns an invalid plan?

**Impact:**
- Error handling paths not tested
- Service stability under provider failures unknown

**Suggested test:**
```csharp
[Fact]
public async Task ResolveAsync_WhenProviderThrows_PropagatesException()
{
    _mockProvider
        .Setup(p => p.CreatePlanAsync(It.IsAny<OperationalToolContext>(), It.IsAny<CancellationToken>()))
        .ThrowsAsync(new TimeoutException("Provider timeout"));
    
    Func<Task> act = () => _service.ResolveAsync(request);
    await act.Should().ThrowAsync<TimeoutException>();
}
```

---

### 11. NO CANCELLATION TOKEN TESTING
**Severity: LOW-MEDIUM**

**Problem:**
- Service properly accepts and forwards CancellationToken
- No test verifies cancellation/timeout behavior
- No test for cancellation propagation

---

### 12. NO VERIFICATION OF ANOMALY DATABASE UPDATE (Service Lines 100-106)
**Severity: MEDIUM**

```csharp
// Service code
var anomalyRecord = dbContext.Anomalies.FirstOrDefault(item => item.Id == anomaly.Id);
if (anomalyRecord is not null)
{
    anomalyRecord.CurrentResolutionTraceId = traceId;
    anomalyRecord.Status = plan.Escalate ? "Escalated" : "Resolved";
    anomalyRecord.UpdatedAtUtc = completedAtUtc;
}
```

**Problem:**
- Service updates Anomaly status, but tests don't verify this
- Tests don't validate that Anomaly.CurrentResolutionTraceId links to new trace
- No verification that UpdatedAtUtc was set

---

## MINOR ISSUES

### 13. Incomplete Tool Name Configuration in SetupSequence (Line 184-186)
Same issue as #2 - mock results don't set ToolName, making it impossible to verify which tool failed.

### 14. Missing Exception Message Assertions (Lines 205-221)
```csharp
await act.Should().ThrowAsync<InvalidOperationException>();
// ❌ Doesn't verify exception message
```

**Better:**
```csharp
await act.Should()
    .ThrowAsync<InvalidOperationException>()
    .WithMessage($"*'{request.AnomalyId}'*");
```

### 15. EmptyToolNames Scenario Not Tested
The "WithEscalation" test has empty ToolNames (line 109), but doesn't explicitly verify that no tool execution occurs. A dedicated test would be clearer.

### 16. Magic Strings in Test Data (Line 56, 102, 133, etc.)
Classifications like "MissingAcknowledgement" should use enum values for type safety.

---

## CODE QUALITY OBSERVATIONS

### Positive Aspects:
- Good use of Fact and Theory attributes
- Proper use of mocks for dependencies
- IDisposable pattern implemented for DbContext cleanup
- Descriptive test names
- Tests organized logically by scenario

### Improvements Needed:
- Add comments explaining complex test setup
- Use factory methods to reduce duplication in request/plan creation
- Consider test fixtures for shared setup
- Use more specific matchers instead of `It.IsAny<T>()`

---

## SUMMARY TABLE

| Issue | Severity | Category | Line(s) |
|-------|----------|----------|---------|
| Shared database name | HIGH | Test Isolation | 32 |
| Mock result missing ToolName | HIGH | Mock Config | 82, 148, 186 |
| ProviderMetadata not initialized | MEDIUM | Mock Config | 92 |
| No database persistence verification | MEDIUM | Assertions | 76-108 |
| Tool name verification not specific | MEDIUM | Assertions | 153-155 |
| Weak ResponseContainsRequiredFields | MEDIUM | Assertions | 257-260 |
| No verification of ActionsTaken | MEDIUM | Assertions | 114-115 |
| WhenToolFails incomplete coverage | MEDIUM | Assertions | 159-192 |
| Theory test incomplete mocks | LOW-MEDIUM | Mock Config | 267-293 |
| No provider failure tests | MEDIUM | Coverage | - |
| No cancellation testing | LOW-MEDIUM | Coverage | - |
| No Anomaly update verification | MEDIUM | Assertions | 100-106 |
| Missing exception messages | LOW | Assertions | 205-221 |

---

## RECOMMENDATIONS (Priority Order)

1. **FIX FIRST:** Use unique database names per test to ensure isolation
2. **FIX FIRST:** Configure mock results with ToolName and meaningful Summary
3. **HIGH:** Add database persistence verification assertions
4. **HIGH:** Make tool verification specific (verify exact tool names)
5. **HIGH:** Strengthen response field assertions to verify actual values
6. **MEDIUM:** Add tests for provider failure scenarios
7. **MEDIUM:** Verify Anomaly record updates in database
8. **MEDIUM:** Add exception message assertions
9. **LOW:** Add cancellation token testing
10. **LOW:** Extract test factories to reduce setup duplication
