# TrueCommerce Verification Checklist Guide

## Overview

This guide provides step-by-step instructions for executing a comprehensive verification checklist to prove 100% bug-free status and 100% test coverage for the TrueCommerce Anomaly Resolution API.

## Quick Start

### Option 1: Automated Verification (Recommended)
```powershell
# Run the complete automated verification
./run_verification.ps1

# With specific options
./run_verification.ps1 -SkipBuild -GenerateReport
```

### Option 2: Manual Verification
Follow the step-by-step instructions in this guide and mark items in `VERIFICATION_CHECKLIST.json`.

---

## Detailed Checklist Items

### 1. All Endpoints Return Correct Status Codes

**What to verify:** Every HTTP endpoint returns the appropriate status code (200, 201, 400, 404, 500, etc.)

**Why it matters:** Incorrect status codes break client applications that depend on status codes for flow control.

**How to verify:**

```bash
# Run controller integration tests
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/OperationalControllerIntegrationTests.cs -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ComprehensiveEndpointIntegrationTests.cs -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/AdvancedEndpointTests.cs -v detailed
```

**What to look for:**
- All tests pass with green checkmarks
- Each endpoint test asserts the correct status code
- Test output shows "passed" count

**Evidence to collect:**
- Test execution output (screenshot or saved output)
- Test results .trx file showing all assertions
- List of endpoints tested with their expected status codes

**Sample test pattern:**
```csharp
[Fact]
public async Task GetHealth_ShouldReturn200_AndHealthyStatus()
{
    var response = await _client.GetAsync("/health");
    Assert.True(response.IsSuccessStatusCode); // Status 200
}
```

**Pass Criteria:** 100% of status code tests pass

---

### 2. All Responses Have Valid JSON Structure

**What to verify:** Every API response is valid JSON with correct schema and data types

**Why it matters:** Malformed JSON causes deserialization errors in clients and breaks integrations.

**How to verify:**

```bash
# Run all integration tests (they deserialize responses)
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/E2E/ -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/Acceptance/ -v detailed
```

**What to look for:**
- All JSON deserialization succeeds
- No "Invalid JSON" or "JSON format error" messages
- All DTO objects populate correctly
- Content-Type headers are `application/json`

**Evidence to collect:**
- Test execution output showing all deserialization tests pass
- Sample response JSON for each endpoint
- Schema validation report (xsd or JSON Schema)

**Sample test pattern:**
```csharp
[Fact]
public async Task GetTriagedEvents_ReturnsValidJson()
{
    var response = await _client.GetAsync("/api/events");
    var json = await response.Content.ReadAsStringAsync();
    var events = JsonSerializer.Deserialize<List<TriagedEventDto>>(json);
    Assert.NotNull(events);
    Assert.All(events, e => Assert.NotNull(e.Id));
}
```

**Pass Criteria:** 100% of responses deserialize successfully with valid schema

---

### 3. No Null Reference Exceptions

**What to verify:** No `NullReferenceException` thrown during build or runtime

**Why it matters:** NullReferenceException crashes the application and indicates missing null checks.

**How to verify:**

```bash
# Build with nullable reference types enabled (enforced in .csproj)
dotnet build --no-restore /p:TreatWarningsAsErrors=true

# Check runtime for NullReferenceException
dotnet test --no-build 2>&1 | grep -i 'nullreferenceexception'

# Run E2E tests that exercise all code paths
dotnet test ./tests/TrueCommerce.Api.Tests/E2E/AnomalyResolutionE2ETests.cs -v detailed
```

**What to look for:**
- Build succeeds with **zero** warnings about nullable types
- No "Cannot use null-coalescing operator on type 'T'" warnings
- Test execution shows no NullReferenceException thrown
- All test assertions pass

**Evidence to collect:**
- Build output log (save with `dotnet build 2>&1 | tee build.log`)
- Full test execution output
- Search output showing zero NullReferenceException matches
- Code review checklist for null safety patterns

**Sample safety patterns:**
```csharp
// Correct: Null-safe member access
var name = person?.Name ?? "Unknown";

// Correct: Guard clause
if (user == null) throw new ArgumentNullException(nameof(user));

// Correct: Null coalescing
var value = obj ?? defaultValue;
```

**Pass Criteria:** Build warnings = 0, Runtime NullReferenceException count = 0

---

### 4. No Unhandled Exceptions

**What to verify:** All exceptions are caught and handled gracefully; none escape to caller unhandled

**Why it matters:** Unhandled exceptions crash the application or return 500 errors without proper error information.

**How to verify:**

```bash
# Run error handling focused tests
dotnet test ./tests/TrueCommerce.Api.Tests/ -v detailed --filter "Exception or Error"

# Run E2E tests to trigger error paths
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/E2EWorkflowTests.cs -v detailed

# Check resilience tests
dotnet test ./tests/TrueCommerce.Api.Tests/Infrastructure/Resilience/ -v detailed

# Run the API and check logs for unhandled exceptions
dotnet run
# Look in logs directory for FATAL level errors
```

**What to look for:**
- All exception tests pass
- No "unhandled exception" messages in logs
- Exception middleware processes all exceptions
- Proper error responses returned (ProblemDetails)

**Evidence to collect:**
- Test results showing all exception handling tests passed
- Application log file (no FATAL entries)
- Sample error response JSON
- Exception handler code review

**Sample error handling:**
```csharp
// In middleware
app.UseExceptionHandler(exceptionHandlerApp =>
{
    exceptionHandlerApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(
            new ProblemDetails { Detail = "An error occurred" }
        );
    });
});
```

**Pass Criteria:** All exception handling tests pass, zero unhandled exceptions in logs

---

### 5. All Error Cases Handled Properly

**What to verify:** Invalid input, missing resources, and business errors return appropriate responses

**Why it matters:** Missing error handling leads to confusing error messages and poor user experience.

**How to verify:**

```bash
# Run comprehensive error scenario tests
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ComprehensiveEndpointIntegrationTests.cs -v detailed

# Run error handling tests
dotnet test ./tests/TrueCommerce.Api.Tests/ -v detailed --filter "Error or Failed or Invalid"

# Run classification error tests
dotnet test ./tests/TrueCommerce.Api.Tests/Classification/ -v detailed
```

**What to look for:**
- Tests for null input return 400 Bad Request
- Tests for missing resources return 404 Not Found
- Tests for validation errors return 400 with problem details
- All error messages are descriptive and helpful

**Evidence to collect:**
- Test results showing all error scenarios tested
- Code coverage report for error handling (>90%)
- Sample error responses for each error type
- Error handling code review

**Error response examples:**
```json
{
  "type": "https://api.example.com/errors/validation",
  "title": "Validation failed",
  "status": 400,
  "detail": "The event ID must be a valid GUID",
  "errors": {
    "eventId": ["Invalid GUID format"]
  }
}
```

**Pass Criteria:** 100% of error scenarios tested and return proper responses

---

### 6. Concurrent Requests Don't Cause Issues

**What to verify:** The API safely handles multiple simultaneous requests without race conditions or deadlocks

**Why it matters:** In production, many users make simultaneous requests; concurrency issues cause data corruption.

**How to verify:**

```bash
# Run broadcasting/concurrent tests
dotnet test ./tests/TrueCommerce.Api.Tests/Broadcasting/SyntheticEventPipelineE2ETests.cs -v detailed

# Run concurrent request tests
dotnet test ./tests/TrueCommerce.Api.Tests/ -v detailed --filter "Concurrent or Parallel"

# Run load test (if API is running)
wrk -t4 -c100 -d30s http://localhost:5000/health
```

**What to look for:**
- No "deadlock" messages in SQL Server logs
- No "lock timeout" errors in application logs
- All concurrent request tests pass
- Load test shows 0 errors even with 100 concurrent connections
- Database transaction isolation intact

**Evidence to collect:**
- Concurrent test results (all passed)
- Load test results showing 0 errors
- SQL Server error log (no deadlocks)
- Application log (no lock timeouts)

**Sample concurrent test:**
```csharp
[Fact]
public async Task MultipleRequests_ConcurrentlySucceed()
{
    var tasks = Enumerable.Range(0, 10)
        .Select(i => _client.GetAsync("/api/events"))
        .ToList();
    
    var responses = await Task.WhenAll(tasks);
    Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode));
}
```

**Pass Criteria:** Zero deadlocks, zero lock timeouts, 100 concurrent requests succeed

---

### 7. Data Consistency Maintained

**What to verify:** Data remains consistent across operations; transactions are atomic; no orphaned records

**Why it matters:** Data inconsistency leads to business logic errors and customer data loss.

**How to verify:**

```bash
# Run repository tests
dotnet test ./tests/TrueCommerce.Api.Tests/Infrastructure/Repositories/ -v detailed

# Run workflow tests
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ResolutionWorkflowTests.cs -v detailed

# Run E2E data consistency tests
dotnet test ./tests/TrueCommerce.Api.Tests/E2E/AnomalyResolutionE2ETests.cs -v detailed

# Check database constraints
# Connect to database and verify foreign keys, unique constraints exist
```

**What to look for:**
- All transaction tests pass (no rollback failures)
- ACID properties verified in multi-step operations
- No orphaned records in database
- Cascade delete behavior works correctly
- Audit trails are maintained

**Evidence to collect:**
- Repository test results (all passed)
- Database schema validation (constraints in place)
- Before/after data state logs
- Transaction audit trail samples
- Orphaned record count (should be 0)

**Sample transaction test:**
```csharp
[Fact]
public async Task CreateEvent_WithExceptionRollsBack()
{
    var initialCount = await _context.TriagedEvents.CountAsync();
    
    try { 
        var result = await _service.CreateAndThrow();
    } 
    catch { /* expected */ }
    
    var finalCount = await _context.TriagedEvents.CountAsync();
    Assert.Equal(initialCount, finalCount); // Transaction rolled back
}
```

**Pass Criteria:** All transaction tests pass, zero orphaned records, ACID properties verified

---

### 8. Performance Requirements Met

**What to verify:** API response times meet requirements (<500ms for standard, <2s for complex)

**Why it matters:** Slow APIs frustrate users and may violate SLAs.

**How to verify:**

```bash
# Run performance tests with assertions
dotnet test ./tests/TrueCommerce.Api.Tests/ -v detailed --filter "Performance"

# Manual performance test: Start API and run load test
dotnet run &
sleep 5
wrk -t4 -c100 -d30s http://localhost:5000/api/events

# Check for N+1 query problems
# Enable EF Core query logging and review logs for duplicate queries
```

**What to look for:**
- Performance tests show response times within SLA
- Load test p95 latency < 500ms for standard endpoints
- No "SELECT N+1" query problems
- Database query execution times reasonable
- Memory usage stable under load

**Evidence to collect:**
- Performance test results with timing assertions
- Load test report (wrk output) with latency stats
- Database query execution plan analysis
- Memory profile from load test
- Slow query logs (should be empty)

**Sample performance test:**
```csharp
[Fact]
public async Task GetEvents_CompletesWithin500ms()
{
    var sw = Stopwatch.StartNew();
    var response = await _client.GetAsync("/api/events");
    sw.Stop();
    
    Assert.True(sw.ElapsedMilliseconds < 500,
        $"Request took {sw.ElapsedMilliseconds}ms, expected < 500ms");
}
```

**Pass Criteria:** p95 response time < 500ms, zero performance test failures

---

### 9. All Unit Tests Passing

**What to verify:** All unit tests for business logic pass

**Why it matters:** Unit tests verify that business logic works correctly in isolation.

**How to verify:**

```bash
# Run all unit tests
dotnet test ./tests/TrueCommerce.Api.Tests/Classification/ErrorClassifierTests.cs -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/Classification/SeverityScorerTests.cs -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/Infrastructure/Repositories/ -v detailed

# Get summary
dotnet test --no-build 2>&1 | tail -20
```

**What to look for:**
- All tests show "passed" result
- No skipped tests (or with clear justification)
- Test count matches expected (50+ unit tests)
- No timeout failures
- Clear test names describing what they test

**Evidence to collect:**
- Full test output showing all tests passed
- Test count verification (target: 50+ unit tests)
- Test result .trx file
- Code coverage report (>85% for unit tests)
- List of any skipped tests with justification

**Pass Criteria:** 100% of unit tests pass (50+ tests), <2 skipped with justification

---

### 10. All Integration Tests Passing

**What to verify:** All integration tests for full workflows pass

**Why it matters:** Integration tests verify that components work together correctly with real dependencies.

**How to verify:**

```bash
# Run all integration tests
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/E2E/ -v detailed
dotnet test ./tests/TrueCommerce.Api.Tests/Agents/ -v detailed

# Get summary
dotnet test --no-build 2>&1 | grep -E "passed|failed"
```

**What to look for:**
- All controller endpoint tests pass
- All E2E workflow tests pass
- All agent integration tests pass
- Database seeding works correctly
- TestWebApplicationFactory functions properly

**Evidence to collect:**
- Full integration test output (all passed)
- Test count verification (target: 40+ integration tests)
- Test result .trx files for each test suite
- Code coverage report (>80% for integration tests)
- E2E workflow screenshots/logs

**Pass Criteria:** 100% of integration tests pass (40+ tests)

---

### 11. No Warnings in Logs

**What to verify:** Application logs contain zero WARNING level entries during normal operation

**Why it matters:** Warnings often indicate subtle bugs that might cause issues later.

**How to verify:**

```bash
# Run API and check for warnings
dotnet run 2>&1 | grep -i "WARNING"

# Check log files for warnings
tail -f ./src/TrueCommerce.Api/logs/api.log | grep -i "WARNING"

# Run tests and check for warnings
dotnet test --no-build 2>&1 | grep -i "WARNING"

# Analyze structured logs (JSON format)
jq '.level' ./src/TrueCommerce.Api/logs/api.log | sort | uniq -c
```

**What to look for:**
- No WARNING level entries in application logs
- No "Deprecated" messages
- No "Potential null reference" warnings at runtime
- All Serilog output clean

**Evidence to collect:**
- Application log file from full test run
- Log analysis showing warning count (should be 0)
- Structured log analysis (JSON format)
- Serilog output file verification
- Screenshot of warning search showing "0 matches"

**Sample log analysis command:**
```bash
# Count log levels
grep -o '\[.*\]' ./src/TrueCommerce.Api/logs/api.log | sort | uniq -c
# Should show: [INF], [ERR], [DBG] but NO [WRN]
```

**Pass Criteria:** Zero WARNING level entries in logs

---

### 12. No Errors in Logs

**What to verify:** No ERROR level entries in logs during normal operation (except in error test scenarios)

**Why it matters:** Errors in logs indicate problems that need attention.

**How to verify:**

```bash
# Run full test suite and check for errors
dotnet test --no-build 2>&1 | grep -i "ERROR"

# Analyze log files
cat ./src/TrueCommerce.Api/logs/*.log | grep -i "ERROR" | grep -v "Testing error" | wc -l

# Count error entries
jq '.level' ./src/TrueCommerce.Api/logs/api.log | grep -i "err" | wc -l
```

**What to look for:**
- No unexpected ERROR entries in logs
- Only ERROR entries from intentional error test scenarios
- All errors logged with full context and stack traces
- No truncated error messages
- Error count = 0 (or only from error handling tests)

**Evidence to collect:**
- Full application log from test run
- Error analysis showing count (should be 0 or only expected)
- Structured log analysis (JSON format)
- Comparison of errors in normal run vs test run
- Screenshot/log showing error count verification

**Sample error analysis:**
```bash
# Extract and count errors
grep '\[ERR' ./src/TrueCommerce.Api/logs/api.log | wc -l
# Should output: 0

# List any errors found
grep '\[ERR' ./src/TrueCommerce.Api/logs/api.log
```

**Pass Criteria:** Zero ERROR level entries outside intentional error test scenarios

---

## Verification Workflow

Execute these steps in order:

### Phase 1: Build Verification
1. ✓ Build solution with strict settings
   ```powershell
   dotnet build --no-restore /p:TreatWarningsAsErrors=true
   ```
   - Expected: Build succeeded, 0 warnings

### Phase 2: Unit Tests
2. ✓ Run unit tests
   ```bash
   dotnet test ./tests/TrueCommerce.Api.Tests/Classification/ -v detailed
   ```
   - Expected: 50+ tests passed

### Phase 3: Integration Tests
3. ✓ Run integration tests
   ```bash
   dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ -v detailed
   ```
   - Expected: 40+ tests passed, all endpoints covered

### Phase 4: E2E Tests
4. ✓ Run end-to-end tests
   ```bash
   dotnet test ./tests/TrueCommerce.Api.Tests/E2E/ -v detailed
   ```
   - Expected: All workflows pass

### Phase 5: Log Analysis
5. ✓ Analyze logs
   ```bash
   cat ./src/TrueCommerce.Api/logs/*.log | grep -i "WARNING\|ERROR"
   ```
   - Expected: 0 warnings, 0 unexpected errors

### Phase 6: Code Coverage
6. ✓ Generate coverage report
   ```bash
   dotnet test ./tests/TrueCommerce.Api.Tests/ --collect:"XPlat Code Coverage"
   ```
   - Expected: >=85% coverage

### Phase 7: Performance
7. ✓ Run performance tests
   ```bash
   dotnet test ./tests/TrueCommerce.Api.Tests/ -v detailed --filter "Performance"
   ```
   - Expected: All performance requirements met

### Phase 8: Load Test
8. ✓ Run load test
   ```bash
   dotnet run &
   sleep 5
   wrk -t4 -c100 -d30s http://localhost:5000/health
   ```
   - Expected: No errors, p95 < 500ms

### Phase 9: Security Check
9. ✓ Verify no sensitive data in logs
   ```bash
   grep -ri 'password\|token\|secret\|api.key\|bearer' ./src/TrueCommerce.Api/logs/
   ```
   - Expected: No matches

### Phase 10: Final Verification
10. ✓ Run complete test suite with report
    ```bash
    dotnet test --no-build -v detailed --logger 'trx;LogFileName=test-results.trx'
    ```
    - Expected: All tests passed, 100% pass rate

---

## Evidence Collection and Storage

### Required Artifacts
- Build output log (`build-output.log`)
- Unit test results (`unit-tests.trx`)
- Integration test results (`integration-tests.trx`)
- E2E test results (`e2e-tests.trx`)
- Code coverage report (LCOV or Cobertura format)
- Application logs (from `src/TrueCommerce.Api/logs/`)
- Performance test results (`performance-test-results.txt`)
- Load test results (`load-test-results.txt`)
- Security scan results (`security-scan.txt`)
- Database schema validation report (`schema-validation.txt`)

### Storage Location
```
docs/verification-evidence/
├── build-output.log
├── unit-tests.trx
├── integration-tests.trx
├── e2e-tests.trx
├── code-coverage.xml
├── performance-test-results.txt
├── load-test-results.txt
├── security-scan.txt
├── schema-validation.txt
└── summary-report.html
```

### Retention Policy
- Keep evidence for minimum 30 days
- Archive after 90 days
- Keep latest verified build indefinitely

---

## Sign-Off and Approval

Once all checklist items pass:

```json
{
  "qa_engineer": "Name - Date",
  "code_reviewer": "Name - Date", 
  "team_lead": "Name - Date",
  "verification_complete_date": "YYYY-MM-DD",
  "notes": "Any special considerations or exceptions"
}
```

---

## Troubleshooting

### Tests fail to run
```bash
# Clean and rebuild
dotnet clean
dotnet build --no-restore
dotnet test --no-build
```

### Database issues
```bash
# Recreate test database
cd tests/TrueCommerce.Api.Tests
dotnet ef database drop --force
dotnet ef database update
```

### Performance test timeout
```bash
# Run with longer timeout
dotnet test --no-build -v detailed --timeout 300000
```

### Log analysis shows too many entries
```bash
# Clear old logs
rm ./src/TrueCommerce.Api/logs/api.*.log
# Run tests again to generate fresh logs
```

---

## Related Documentation

- [VERIFICATION_CHECKLIST.json](./VERIFICATION_CHECKLIST.json) - Structured checklist data
- [README.md](./README.md) - Project overview
- [LOCAL_DEPLOYMENT.md](./LOCAL_DEPLOYMENT.md) - Setup and run instructions
- Test results directory: `./docs/verification-evidence/`

---

**Last Updated:** 2026-07-09  
**Status:** Ready for execution  
**Automation Script:** `./run_verification.ps1`
