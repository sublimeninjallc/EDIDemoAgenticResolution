# TrueCommerce Verification Checklist - Quick Reference

## One-Line Summary per Item

| # | Item | Status | Check Command | Pass Criteria |
|---|------|--------|----------------|---------------|
| 1 | Status Codes | ⬜ | `dotnet test ./tests/.../Controllers/ -v` | All 200/400/404 assertions pass |
| 2 | Response JSON | ⬜ | `dotnet test ./tests/.../Controllers/ -v` | All responses deserialize correctly |
| 3 | No Null Refs | ⬜ | `dotnet build /p:TreatWarningsAsErrors=true` | 0 build warnings |
| 4 | Exception Handling | ⬜ | `dotnet test --filter "Exception" -v` | All error paths handled |
| 5 | Error Cases | ⬜ | `dotnet test --filter "Error" -v` | 400/404/500 responses correct |
| 6 | Concurrency | ⬜ | `dotnet test --filter "Concurrent" -v` | 0 deadlocks, 100 concurrent OK |
| 7 | Data Consistency | ⬜ | `dotnet test ./tests/.../Repositories/ -v` | Transactions atomic, no orphans |
| 8 | Performance | ⬜ | `dotnet test --filter "Performance" -v` | p95 < 500ms |
| 9 | Unit Tests | ⬜ | `dotnet test ./tests/.../Classification/ -v` | 50+ tests pass |
| 10 | Integration Tests | ⬜ | `dotnet test ./tests/.../Controllers/ -v` | 40+ tests pass |
| 11 | No Warnings | ⬜ | `grep WARNING ./logs/*.log \| wc -l` | Count = 0 |
| 12 | No Errors | ⬜ | `grep ERROR ./logs/*.log \| wc -l` | Count = 0 |

---

## Execute in This Order

### 1. One-Line Verification (5 minutes)
```powershell
dotnet build --no-restore /p:TreatWarningsAsErrors=true && `
  dotnet test --no-build 2>&1 | tail -5
```
✓ Build passes, all tests pass

### 2. Full Automated Run (15 minutes)
```powershell
./run_verification.ps1
```
✓ All automation scripts pass, report generated

### 3. Manual Log Review (5 minutes)
```bash
cat ./src/TrueCommerce.Api/logs/*.log | grep -E "WARNING|ERROR" | wc -l
```
✓ Count should be 0

---

## Status Tracking

Update this as you complete each item:

```json
{
  "checklist_status": {
    "1_status_codes": "PASS",
    "2_response_json": "PASS",
    "3_null_references": "PASS",
    "4_exception_handling": "PASS",
    "5_error_cases": "PASS",
    "6_concurrency": "PASS",
    "7_data_consistency": "PASS",
    "8_performance": "PASS",
    "9_unit_tests": "PASS",
    "10_integration_tests": "PASS",
    "11_no_warnings": "PASS",
    "12_no_errors": "PASS"
  },
  "overall_status": "COMPLETE",
  "verified_date": "2026-07-09",
  "verified_by": "Your Name"
}
```

---

## Test Command Cheat Sheet

**All Tests**
```bash
dotnet test --no-build -v detailed
```

**Unit Tests Only**
```bash
dotnet test ./tests/TrueCommerce.Api.Tests/Classification/ -v detailed
```

**Integration Tests Only**
```bash
dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ -v detailed
```

**E2E Tests Only**
```bash
dotnet test ./tests/TrueCommerce.Api.Tests/E2E/ -v detailed
```

**With Code Coverage**
```bash
dotnet test --collect:"XPlat Code Coverage" --results-directory coverage
```

**Save Results to File**
```bash
dotnet test --no-build --logger "trx;LogFileName=results.trx" -v detailed
```

**Filter by Name**
```bash
dotnet test --filter "Status or Json or Error" -v detailed
```

---

## Quick Checks

### Build is clean?
```bash
dotnet build --no-restore 2>&1 | grep -i warning
# Should return: (empty)
```

### All tests pass?
```bash
dotnet test --no-build 2>&1 | grep -E "failed|passed" | tail -1
# Should show: X passed, 0 failed
```

### Logs are clean?
```bash
grep -c ERROR ./src/TrueCommerce.Api/logs/*.log
grep -c WARNING ./src/TrueCommerce.Api/logs/*.log
# Both should return: 0
```

### Coverage is good?
```bash
# Run with coverage collection
dotnet test --collect:"XPlat Code Coverage" -v quiet
# Check coverage/*/coverage.cobertura.xml for percentages
```

---

## Evidence Files Location

All evidence saved to:
```
./docs/verification-evidence/
```

**Key files:**
- `build-output.log` - Build verification
- `unit-tests.trx` - Unit test results
- `integration-tests.trx` - Integration test results
- `e2e-tests.trx` - E2E test results
- `verification-YYYY-MM-DD-HHMMSS.log` - Automated run log

---

## Common Issues & Quick Fixes

**"No tests found"**
```bash
dotnet test --no-build -v minimal
```

**"Database locked"**
```bash
# Stop any running instances
# Then run: dotnet clean && dotnet build
```

**"Test timeout"**
```bash
dotnet test --no-build --timeout 300000
```

**"Build fails"**
```bash
dotnet clean
dotnet build --no-restore
```

---

## Pass/Fail Decision Matrix

✅ **PASS when:**
- 12/12 items checked
- All status codes correct
- All responses valid JSON  
- 0 NullReferenceException
- All exceptions handled
- All error cases tested
- No concurrency issues
- Data consistent
- Performance OK
- All unit tests pass (50+)
- All integration tests pass (40+)
- 0 log warnings
- 0 log errors

❌ **FAIL when:**
- Any status code wrong
- JSON parse fails
- NullReferenceException found
- Unhandled exception found
- Error case missing
- Deadlock occurs
- Orphaned records found
- Performance < SLA
- Any unit test fails
- Any integration test fails
- Log warnings > 0
- Log errors > 0

---

## Sign-Off Template

```
Verification Completed: _____ (Y/N)
Date: _______________
QA Engineer: _______________
Code Reviewer: _______________
Team Lead: _______________

Evidence Location: ./docs/verification-evidence/
Test Results: ./docs/verification-evidence/verification-YYYY-MM-DD.log

Notes:
_________________________________________________
_________________________________________________
```

---

## Automated Check Script (PowerShell)

Save as `quick-check.ps1`:

```powershell
Write-Host "TrueCommerce Quick Verification" -ForegroundColor Cyan

# Build
Write-Host "Checking build..." -ForegroundColor Yellow
$build = dotnet build --no-restore 2>&1 | Select-String -Pattern "error|warning"
if ($build) {
    Write-Host "✗ Build has issues" -ForegroundColor Red
    $build
} else {
    Write-Host "✓ Build clean" -ForegroundColor Green
}

# Tests
Write-Host "Checking tests..." -ForegroundColor Yellow
$tests = dotnet test --no-build 2>&1 | Select-String -Pattern "failed"
if ($tests) {
    Write-Host "✗ Tests failing" -ForegroundColor Red
} else {
    Write-Host "✓ Tests passing" -ForegroundColor Green
}

# Logs
Write-Host "Checking logs..." -ForegroundColor Yellow
$errors = @(Get-ChildItem ./src/TrueCommerce.Api/logs -Filter "*.log" -ErrorAction SilentlyContinue |
    ForEach-Object { Select-String -Path $_.FullName -Pattern '\[ERR' } |
    Where-Object { $_ -notmatch "Testing error|Expected error" })
Write-Host "  Errors: $($errors.Count)" -ForegroundColor $(if($errors.Count -eq 0) {'Green'} else {'Red'})

$warnings = @(Get-ChildItem ./src/TrueCommerce.Api/logs -Filter "*.log" -ErrorAction SilentlyContinue |
    ForEach-Object { Select-String -Path $_.FullName -Pattern '\[WRN' })
Write-Host "  Warnings: $($warnings.Count)" -ForegroundColor $(if($warnings.Count -eq 0) {'Green'} else {'Yellow'})

Write-Host "---" -ForegroundColor Cyan
Write-Host "Run full verification: ./run_verification.ps1" -ForegroundColor Cyan
```

Run with: `./quick-check.ps1`

---

**Print this page and mark boxes as you complete each item.**
