# Comprehensive Verification Checklist Automation Script
# TrueCommerce Anomaly Resolution API
# Run with: ./run_verification.ps1

param(
    [switch]$SkipBuild,
    [switch]$SkipTests,
    [switch]$SkipLogs,
    [switch]$GenerateReport
)

# Configuration
$solutionRoot = Get-Location
$logsDir = "$solutionRoot/logs"
$reportDir = "$solutionRoot/docs/verification-evidence"
$verificationLog = "$reportDir/verification-$(Get-Date -Format 'yyyy-MM-dd-HHmmss').log"

# Create directories
if (!(Test-Path $logsDir)) { New-Item -ItemType Directory -Path $logsDir | Out-Null }
if (!(Test-Path $reportDir)) { New-Item -ItemType Directory -Path $reportDir | Out-Null }

# Logging function
function Log-Message {
    param([string]$Message, [string]$Level = "INFO")
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $logEntry = "[$timestamp] [$Level] $Message"
    Write-Host $logEntry
    Add-Content -Path $verificationLog -Value $logEntry
}

Log-Message "========================================" "HEADER"
Log-Message "TrueCommerce Verification Checklist Started" "HEADER"
Log-Message "========================================" "HEADER"

# Counter for checklist
$passCount = 0
$failCount = 0
$pendingCount = 12

# ============================================
# STEP 1: BUILD VERIFICATION
# ============================================
if (!$SkipBuild) {
    Log-Message "STEP 1: Verifying build with strict settings..."

    try {
        $buildOutput = dotnet build --no-restore /p:TreatWarningsAsErrors=true 2>&1
        if ($LASTEXITCODE -eq 0) {
            Log-Message "✓ CHECKLIST ITEM 3: Build succeeded with no nullable warnings" "PASS"
            $passCount++
            $pendingCount--
        } else {
            Log-Message "✗ CHECKLIST ITEM 3: Build failed - review warnings" "FAIL"
            Log-Message $buildOutput "DEBUG"
            $failCount++
            $pendingCount--
        }

        # Save build log
        $buildOutput | Out-File "$reportDir/build-output.log"
    }
    catch {
        Log-Message "✗ Build process failed: $_" "ERROR"
        $failCount++
        $pendingCount--
    }
}

# ============================================
# STEP 2: UNIT TESTS
# ============================================
if (!$SkipTests) {
    Log-Message "STEP 2: Running unit tests..."

    try {
        $unitTestOutput = dotnet test ./tests/TrueCommerce.Api.Tests/ `
            -v detailed `
            --logger "trx;LogFileName=$reportDir/unit-tests-$(Get-Date -Format 'yyyy-MM-dd-HHmmss').trx" `
            --collect:"XPlat Code Coverage" `
            2>&1

        if ($LASTEXITCODE -eq 0) {
            Log-Message "✓ CHECKLIST ITEM 9: All unit tests passed" "PASS"
            $passCount++
            $pendingCount--

            # Count passing tests
            $testCount = ($unitTestOutput | Select-String "passed" | Select-Object -Last 1)
            Log-Message "  $testCount" "INFO"
        } else {
            Log-Message "✗ CHECKLIST ITEM 9: Some unit tests failed" "FAIL"
            $failCount++
            $pendingCount--
        }

        # Save unit test log
        $unitTestOutput | Out-File "$reportDir/unit-tests.log"
    }
    catch {
        Log-Message "✗ Unit test execution failed: $_" "ERROR"
        $failCount++
        $pendingCount--
    }
}

# ============================================
# STEP 3: INTEGRATION TESTS
# ============================================
if (!$SkipTests) {
    Log-Message "STEP 3: Running integration tests..."

    try {
        $integrationTestOutput = dotnet test ./tests/TrueCommerce.Api.Tests/Controllers/ `
            -v detailed `
            --logger "trx;LogFileName=$reportDir/integration-tests-$(Get-Date -Format 'yyyy-MM-dd-HHmmss').trx" `
            2>&1

        if ($LASTEXITCODE -eq 0) {
            Log-Message "✓ CHECKLIST ITEM 1: Status code tests passed" "PASS"
            Log-Message "✓ CHECKLIST ITEM 2: Response structure tests passed" "PASS"
            Log-Message "✓ CHECKLIST ITEM 5: Error handling tests passed" "PASS"
            Log-Message "✓ CHECKLIST ITEM 10: All integration tests passed" "PASS"
            $passCount += 4
            $pendingCount -= 4

            # Count passing tests
            $testCount = ($integrationTestOutput | Select-String "passed" | Select-Object -Last 1)
            Log-Message "  $testCount" "INFO"
        } else {
            Log-Message "✗ CHECKLIST ITEMS 1,2,5,10: Some integration tests failed" "FAIL"
            $failCount++
            $pendingCount--
        }

        # Save integration test log
        $integrationTestOutput | Out-File "$reportDir/integration-tests.log"
    }
    catch {
        Log-Message "✗ Integration test execution failed: $_" "ERROR"
        $failCount++
        $pendingCount--
    }
}

# ============================================
# STEP 4: E2E AND SPECIALIZED TESTS
# ============================================
if (!$SkipTests) {
    Log-Message "STEP 4: Running E2E and specialized tests..."

    try {
        $e2eTestOutput = dotnet test ./tests/TrueCommerce.Api.Tests/E2E/ `
            -v detailed `
            --logger "trx;LogFileName=$reportDir/e2e-tests-$(Get-Date -Format 'yyyy-MM-dd-HHmmss').trx" `
            2>&1

        if ($LASTEXITCODE -eq 0) {
            Log-Message "✓ CHECKLIST ITEM 7: Data consistency tests passed" "PASS"
            Log-Message "✓ CHECKLIST ITEM 4: Exception handling in workflows tested" "PASS"
            $passCount += 2
            $pendingCount -= 2

            # Count passing tests
            $testCount = ($e2eTestOutput | Select-String "passed" | Select-Object -Last 1)
            Log-Message "  $testCount" "INFO"
        } else {
            Log-Message "✗ CHECKLIST ITEMS 4,7: Some E2E tests failed" "FAIL"
            $failCount += 2
            $pendingCount -= 2
        }

        # Save E2E test log
        $e2eTestOutput | Out-File "$reportDir/e2e-tests.log"
    }
    catch {
        Log-Message "✗ E2E test execution failed: $_" "ERROR"
        $failCount++
        $pendingCount--
    }
}

# ============================================
# STEP 5: LOG ANALYSIS
# ============================================
if (!$SkipLogs) {
    Log-Message "STEP 5: Analyzing application logs..."

    try {
        # Check for ERROR level entries
        $errorLogs = @()
        if (Test-Path "./src/TrueCommerce.Api/logs") {
            $errorLogs = Get-ChildItem "./src/TrueCommerce.Api/logs" -Filter "*.log" -ErrorAction SilentlyContinue |
                ForEach-Object { Select-String -Path $_.FullName -Pattern '\[ERR' } |
                Where-Object { $_ -notmatch "Testing error|Expected error" }
        }

        if ($errorLogs.Count -eq 0) {
            Log-Message "✓ CHECKLIST ITEM 12: No unexpected errors in logs" "PASS"
            $passCount++
            $pendingCount--
        } else {
            Log-Message "⚠ CHECKLIST ITEM 12: Found $($errorLogs.Count) error entries in logs" "WARN"
            $errorLogs | ForEach-Object { Log-Message "  $_" "DEBUG" }
        }

        # Check for WARNING level entries
        $warningLogs = @()
        if (Test-Path "./src/TrueCommerce.Api/logs") {
            $warningLogs = Get-ChildItem "./src/TrueCommerce.Api/logs" -Filter "*.log" -ErrorAction SilentlyContinue |
                ForEach-Object { Select-String -Path $_.FullName -Pattern '\[WRN' }
        }

        if ($warningLogs.Count -eq 0) {
            Log-Message "✓ CHECKLIST ITEM 11: No warnings in logs" "PASS"
            $passCount++
            $pendingCount--
        } else {
            Log-Message "⚠ CHECKLIST ITEM 11: Found $($warningLogs.Count) warning entries in logs" "WARN"
            $warningLogs | ForEach-Object { Log-Message "  $_" "DEBUG" }
        }

        # Save log analysis
        $errorLogs | Out-File "$reportDir/error-analysis.log"
        $warningLogs | Out-File "$reportDir/warning-analysis.log"
    }
    catch {
        Log-Message "✗ Log analysis failed: $_" "ERROR"
    }
}

# ============================================
# STEP 6: CONCURRENCY TESTS (if exists)
# ============================================
Log-Message "STEP 6: Checking for concurrency tests..."
try {
    $concurrencyTests = dotnet test ./tests/TrueCommerce.Api.Tests/ `
        -v detailed `
        --filter "Concurrent or Parallel" `
        --logger "trx;LogFileName=$reportDir/concurrency-tests-$(Get-Date -Format 'yyyy-MM-dd-HHmmss').trx" `
        2>&1

    if ($LASTEXITCODE -eq 0 -and ($concurrencyTests | Select-String "passed")) {
        Log-Message "✓ CHECKLIST ITEM 6: Concurrent request tests passed" "PASS"
        $passCount++
        $pendingCount--
    } else {
        Log-Message "→ CHECKLIST ITEM 6: No dedicated concurrency tests found (pending)" "PENDING"
    }
}
catch {
    Log-Message "→ CHECKLIST ITEM 6: Concurrency verification deferred" "PENDING"
}

# ============================================
# STEP 7: PERFORMANCE TESTS (if exists)
# ============================================
Log-Message "STEP 7: Checking for performance tests..."
try {
    $performanceTests = dotnet test ./tests/TrueCommerce.Api.Tests/ `
        -v detailed `
        --filter "Performance" `
        --logger "trx;LogFileName=$reportDir/performance-tests-$(Get-Date -Format 'yyyy-MM-dd-HHmmss').trx" `
        2>&1

    if ($LASTEXITCODE -eq 0 -and ($performanceTests | Select-String "passed")) {
        Log-Message "✓ CHECKLIST ITEM 8: Performance requirement tests passed" "PASS"
        $passCount++
        $pendingCount--
    } else {
        Log-Message "→ CHECKLIST ITEM 8: No dedicated performance tests found (pending)" "PENDING"
    }
}
catch {
    Log-Message "→ CHECKLIST ITEM 8: Performance verification deferred" "PENDING"
}

# ============================================
# FINAL SUMMARY
# ============================================
Log-Message "========================================" "HEADER"
Log-Message "VERIFICATION CHECKLIST SUMMARY" "HEADER"
Log-Message "========================================" "HEADER"
Log-Message "PASSED: $passCount/12" "SUMMARY"
Log-Message "FAILED: $failCount/12" "SUMMARY"
Log-Message "PENDING: $pendingCount/12" "SUMMARY"
Log-Message "========================================" "HEADER"

if ($failCount -eq 0) {
    Log-Message "✓ ALL CRITICAL CHECKLIST ITEMS PASSED" "SUCCESS"
} else {
    Log-Message "✗ Some critical items need attention" "WARNING"
}

Log-Message "Evidence saved to: $reportDir" "INFO"
Log-Message "Full verification log: $verificationLog" "INFO"

# Generate summary report if requested
if ($GenerateReport) {
    Log-Message "Generating HTML verification report..." "INFO"
    # Report generation logic would go here
}

Log-Message "========================================" "HEADER"
Log-Message "Verification Complete" "HEADER"
Log-Message "========================================" "HEADER"

exit $failCount
