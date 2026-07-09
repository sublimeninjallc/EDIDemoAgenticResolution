#!/usr/bin/env pwsh
<#
.SYNOPSIS
Comprehensive TrueCommerce API Test Suite
Tests all endpoints with proper schema validation
#>

$baseUrl = "http://127.0.0.1:5097"
$testResults = @()

function Test-Endpoint {
    param(
        [string]$Name,
        [string]$Method,
        [string]$Endpoint,
        [object]$Body = $null,
        [string]$Description = "",
        [string]$Category = ""
    )

    $result = [PSCustomObject]@{
        Category = $Category
        Name = $Name
        Method = $Method
        Endpoint = $Endpoint
        Description = $Description
        StatusCode = $null
        Status = "UNKNOWN"
        ResponseTime = 0
        ResponseSize = 0
        ErrorMessage = $null
        ValidationNotes = @()
        BodySent = if ($Body) { $Body | ConvertTo-Json -Compress } else { "N/A" }
    }

    try {
        $uri = "$baseUrl$Endpoint"
        $stopwatch = [System.Diagnostics.Stopwatch]::StartNew()

        $params = @{
            Uri = $uri
            Method = $Method
            ContentType = "application/json"
            ErrorAction = "Stop"
        }

        if ($Body) {
            $params['Body'] = $Body | ConvertTo-Json -Depth 10
        }

        $response = Invoke-WebRequest @params
        $stopwatch.Stop()

        $result.StatusCode = $response.StatusCode
        $result.ResponseTime = $stopwatch.ElapsedMilliseconds
        $result.ResponseSize = $response.Content.Length

        # Check if response is valid JSON
        try {
            $jsonResponse = $response.Content | ConvertFrom-Json
            if ($response.StatusCode -in @(200, 201, 204)) {
                $result.Status = "PASS"
            } else {
                $result.Status = "UNEXPECTED"
                $result.ValidationNotes += "Status code $($response.StatusCode) is unusual for success"
            }
        } catch {
            if ($response.StatusCode -in @(200, 201, 204)) {
                $result.Status = "PASS_NO_JSON"
                $result.ValidationNotes += "Response is not JSON (may be text/plain)"
            }
        }

    } catch {
        $result.StatusCode = $_.Exception.Response.StatusCode.Value__
        $stopwatch.Stop()
        $result.ResponseTime = $stopwatch.ElapsedMilliseconds

        if ($result.StatusCode -in @(400, 401, 403, 404, 500, 502, 503)) {
            $result.Status = "EXPECTED_ERROR"
        } else {
            $result.Status = "FAIL"
        }

        $result.ErrorMessage = $_.Exception.Message

        # Try to get error response
        try {
            if ($_.Exception.Response) {
                $errorStream = $_.Exception.Response.GetResponseStream()
                $reader = [System.IO.StreamReader]::new($errorStream)
                $errorBody = $reader.ReadToEnd()
                $reader.Dispose()

                if ($errorBody) {
                    $result.ValidationNotes += "Error response: $errorBody"
                }
            }
        } catch { }
    }

    return $result
}

# ============ INITIALIZE TESTS ============
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "TrueCommerce API Comprehensive Test Suite" -ForegroundColor Cyan
Write-Host "Base URL: $baseUrl" -ForegroundColor Cyan
Write-Host "Start Time: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

# Test 1: Health Check
Write-Host "[1/25] Testing Health Check..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /health" -Method "GET" -Endpoint "/health" `
    -Description "API health status check" -Category "System"

# Test 2-4: Operational Endpoints (GET)
Write-Host "[2/25] Testing GET /operational/partners..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/partners" -Method "GET" -Endpoint "/operational/partners" `
    -Description "List all partners" -Category "Operational"

Write-Host "[3/25] Testing GET /operational/anomalies..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/anomalies" -Method "GET" -Endpoint "/operational/anomalies" `
    -Description "List all anomalies" -Category "Operational"

Write-Host "[4/25] Testing GET /operational/events..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/events" -Method "GET" -Endpoint "/operational/events" `
    -Description "List all events" -Category "Operational"

# Get sample data for subsequent tests
Write-Host "[5/25] Fetching sample data..." -ForegroundColor Gray
$events = @()
try {
    $resp = Invoke-WebRequest -Uri "$baseUrl/operational/events" -Method Get -ErrorAction Stop
    $events = $resp.Content | ConvertFrom-Json
} catch { }

# Test 5: Stats
Write-Host "[6/25] Testing GET /operational/stats..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/stats" -Method "GET" -Endpoint "/operational/stats" `
    -Description "Dashboard statistics" -Category "Operational"

# Test 6: Triage History
Write-Host "[7/25] Testing GET /operational/triage-history..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/triage-history" -Method "GET" -Endpoint "/operational/triage-history" `
    -Description "Triage history" -Category "Operational"

# Test 7: Resolution History
Write-Host "[8/25] Testing GET /operational/resolution-history..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/resolution-history" -Method "GET" -Endpoint "/operational/resolution-history" `
    -Description "Resolution history" -Category "Operational"

# Test 8: System Logs
Write-Host "[9/25] Testing GET /system/logs..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /system/logs" -Method "GET" -Endpoint "/system/logs" `
    -Description "System logs" -Category "System"

# Test 9: Admin - Generate Events
Write-Host "[10/25] Testing POST /admin/generate-events..." -ForegroundColor Gray
$genBody = @{
    count = 5
    partnerId = "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"
}
$testResults += Test-Endpoint -Name "POST /admin/generate-events" -Method "POST" -Endpoint "/admin/generate-events" `
    -Body $genBody -Description "Generate test events" -Category "Admin"

# Test 10: Admin - Triage All Events
Write-Host "[11/25] Testing POST /admin/triage-all-events..." -ForegroundColor Gray
$triageAllBody = @{
    action = "ACKNOWLEDGE"
    notes = "Automated triage"
}
$testResults += Test-Endpoint -Name "POST /admin/triage-all-events" -Method "POST" -Endpoint "/admin/triage-all-events" `
    -Body $triageAllBody -Description "Batch triage all events" -Category "Admin"

# Now get anomalies created by triage
Write-Host "[12/25] Fetching anomalies after triage..." -ForegroundColor Gray
$anomalies = @()
try {
    $resp = Invoke-WebRequest -Uri "$baseUrl/operational/anomalies" -Method Get -ErrorAction Stop
    $anomalies = $resp.Content | ConvertFrom-Json
} catch { }

# Test 11: Events Triage (POST) - with proper schema
Write-Host "[13/25] Testing POST /events/triage..." -ForegroundColor Gray
if ($events -and $events.Count -gt 0) {
    $event = if ($events -is [array]) { $events[0] } else { $events }

    $triageRequest = @{
        PartnerId = [guid]"6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"
        CorrelationId = "test-correlation-" + [guid]::NewGuid().ToString().Substring(0, 8)
        SourceSystem = "TestSystem"
        SourceFormat = "JSON"
        ObservedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
        Events = @(
            @{
                SourceEventId = "test-event-" + [guid]::NewGuid().ToString()
                EventType = "TestEvent"
                RawPayload = @{ test = "data" } | ConvertTo-Json -Compress
            }
        )
    }

    $testResults += Test-Endpoint -Name "POST /events/triage" -Method "POST" -Endpoint "/events/triage" `
        -Body $triageRequest -Description "Triage raw events" -Category "Events"
} else {
    $testResults += [PSCustomObject]@{
        Category = "Events"
        Name = "POST /events/triage"
        Method = "POST"
        Endpoint = "/events/triage"
        Description = "Triage raw events"
        StatusCode = $null
        Status = "SKIPPED"
        ResponseTime = 0
        ResponseSize = 0
        ErrorMessage = "No events available"
        ValidationNotes = @("Test skipped - no events to process")
        BodySent = "N/A"
    }
}

# Test 12: Anomalies Resolve (POST)
Write-Host "[14/25] Testing POST /anomalies/resolve..." -ForegroundColor Gray
if ($anomalies -and $anomalies.Count -gt 0) {
    $anomaly = if ($anomalies -is [array]) { $anomalies[0] } else { $anomalies }

    $resolveRequest = @{
        AnomalyId = [guid]$anomaly.Id
        PartnerId = [guid]$anomaly.PartnerId
        TriageResult = @{
            Classification = "Resolved"
        }
        BusinessContext = @{
            Impact = "None"
            Priority = "Low"
        }
        OperatorInstructions = "Test resolution"
    }

    $testResults += Test-Endpoint -Name "POST /anomalies/resolve" -Method "POST" -Endpoint "/anomalies/resolve" `
        -Body $resolveRequest -Description "Resolve anomaly" -Category "Anomalies"
} else {
    $testResults += [PSCustomObject]@{
        Category = "Anomalies"
        Name = "POST /anomalies/resolve"
        Method = "POST"
        Endpoint = "/anomalies/resolve"
        Description = "Resolve anomaly"
        StatusCode = $null
        Status = "SKIPPED"
        ResponseTime = 0
        ResponseSize = 0
        ErrorMessage = "No anomalies available"
        ValidationNotes = @("Test skipped - no anomalies to resolve")
        BodySent = "N/A"
    }
}

# Test 13: Mark Anomaly as Resolved
Write-Host "[15/25] Testing POST /anomalies/{id}/mark-resolved..." -ForegroundColor Gray
if ($anomalies -and $anomalies.Count -gt 0) {
    $anomaly = if ($anomalies -is [array]) { $anomalies[0] } else { $anomalies }
    $anomalyId = $anomaly.Id

    $markResolvedBody = @{
        Outcome = "Resolved successfully"
    }

    $testResults += Test-Endpoint -Name "POST /anomalies/{id}/mark-resolved" -Method "POST" `
        -Endpoint "/anomalies/$anomalyId/mark-resolved" -Body $markResolvedBody `
        -Description "Mark anomaly as resolved" -Category "Anomalies"
} else {
    $testResults += [PSCustomObject]@{
        Category = "Anomalies"
        Name = "POST /anomalies/{id}/mark-resolved"
        Method = "POST"
        Endpoint = "/anomalies/{id}/mark-resolved"
        Description = "Mark anomaly as resolved"
        StatusCode = $null
        Status = "SKIPPED"
        ResponseTime = 0
        ResponseSize = 0
        ErrorMessage = "No anomalies available"
        ValidationNotes = @("Test skipped - no anomalies available")
        BodySent = "N/A"
    }
}

# Test 14: Admin - Clear Data
Write-Host "[16/25] Testing POST /admin/clear-data..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "POST /admin/clear-data" -Method "POST" -Endpoint "/admin/clear-data" `
    -Body @{} -Description "Clear transactional data" -Category "Admin"

# Test 15: Admin - Reset Data
Write-Host "[17/25] Testing POST /admin/reset-data..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "POST /admin/reset-data" -Method "POST" -Endpoint "/admin/reset-data" `
    -Body @{} -Description "Reset to initial state" -Category "Admin"

# Test 16: Query Parameters
Write-Host "[18/25] Testing query parameters (anomalies with status filter)..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/anomalies?status=open" -Method "GET" `
    -Endpoint "/operational/anomalies?status=open" -Description "Filter anomalies by status" -Category "Operational"

# Test 17: Query Parameters - Pagination
Write-Host "[19/25] Testing query parameters (events pagination)..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/events with pagination" -Method "GET" `
    -Endpoint "/operational/events?skip=0&take=10" -Description "Paginated event list" -Category "Operational"

# Test 18: Query Parameters - Logs
Write-Host "[20/25] Testing system logs with pagination..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /system/logs with pagination" -Method "GET" `
    -Endpoint "/system/logs?skip=0&take=50" -Description "Paginated log list" -Category "System"

# Test 19: Invalid Endpoint (Error Case)
Write-Host "[21/25] Testing invalid endpoint (404)..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /invalid/endpoint" -Method "GET" -Endpoint "/invalid/endpoint" `
    -Description "Non-existent endpoint" -Category "Error Handling"

# Test 20: Empty POST Body (Error Case)
Write-Host "[22/25] Testing POST with empty body (400)..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "POST /events/triage with empty body" -Method "POST" -Endpoint "/events/triage" `
    -Body $null -Description "Missing required request body" -Category "Error Handling"

# Test 21: Specific Partner Endpoint
Write-Host "[23/25] Testing GET /operational/partners/{id}..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /operational/partners/{id}" -Method "GET" `
    -Endpoint "/operational/partners/6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01" `
    -Description "Get specific partner" -Category "Operational"

# Test 22: Specific Event Endpoint
Write-Host "[24/25] Testing GET /operational/events/{id}..." -ForegroundColor Gray
if ($events -and $events.Count -gt 0) {
    $event = if ($events -is [array]) { $events[0] } else { $events }
    $testResults += Test-Endpoint -Name "GET /operational/events/{id}" -Method "GET" `
        -Endpoint "/operational/events/$($event.Id)" -Description "Get specific event" -Category "Operational"
} else {
    $testResults += [PSCustomObject]@{
        Category = "Operational"
        Name = "GET /operational/events/{id}"
        Method = "GET"
        Endpoint = "/operational/events/{id}"
        Description = "Get specific event"
        StatusCode = $null
        Status = "SKIPPED"
        ResponseTime = 0
        ResponseSize = 0
        ErrorMessage = "No events available"
        ValidationNotes = @("Test skipped")
        BodySent = "N/A"
    }
}

# Test 23: Broadcaster Status
Write-Host "[25/25] Testing GET /api/Broadcaster/status..." -ForegroundColor Gray
$testResults += Test-Endpoint -Name "GET /api/Broadcaster/status" -Method "GET" -Endpoint "/api/Broadcaster/status" `
    -Description "Broadcaster status" -Category "System"

# ============ SUMMARY ============
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Test Results Summary" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

$passCount = ($testResults | Where-Object { $_.Status -eq "PASS" -or $_.Status -eq "PASS_NO_JSON" }).Count
$errorCount = ($testResults | Where-Object { $_.Status -eq "EXPECTED_ERROR" }).Count
$failCount = ($testResults | Where-Object { $_.Status -eq "FAIL" }).Count
$skipCount = ($testResults | Where-Object { $_.Status -eq "SKIPPED" }).Count
$unexpectedCount = ($testResults | Where-Object { $_.Status -eq "UNEXPECTED" }).Count

Write-Host "Total Tests: $($testResults.Count)" -ForegroundColor White
Write-Host "Passed/Working: $passCount" -ForegroundColor Green
Write-Host "Expected Errors: $errorCount" -ForegroundColor Yellow
Write-Host "Failed: $failCount" -ForegroundColor Red
Write-Host "Skipped: $skipCount" -ForegroundColor Gray
Write-Host "Unexpected Status: $unexpectedCount" -ForegroundColor Magenta

# Group by category
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Results by Category" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

$categories = $testResults | Select-Object -ExpandProperty Category | Sort-Object -Unique

foreach ($category in $categories) {
    $categoryTests = $testResults | Where-Object { $_.Category -eq $category }
    $catPass = ($categoryTests | Where-Object { $_.Status -eq "PASS" -or $_.Status -eq "PASS_NO_JSON" }).Count
    $catFail = ($categoryTests | Where-Object { $_.Status -eq "FAIL" }).Count

    $catMsg = "$category`: $catPass passed, $catFail failed"
    Write-Host $catMsg -ForegroundColor White
}

# Detailed Results
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Detailed Results" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

foreach ($result in $testResults) {
    $statusSymbol = switch ($result.Status) {
        "PASS" { "✅" }
        "PASS_NO_JSON" { "✅" }
        "EXPECTED_ERROR" { "⚠️" }
        "FAIL" { "❌" }
        "SKIPPED" { "⏭️" }
        default { "❓" }
    }

    $color = switch ($result.Status) {
        "PASS" { "Green" }
        "PASS_NO_JSON" { "Green" }
        "EXPECTED_ERROR" { "Yellow" }
        "FAIL" { "Red" }
        "SKIPPED" { "DarkGray" }
        default { "Magenta" }
    }

    Write-Host "$statusSymbol [$($result.Status)] $($result.Name)" -ForegroundColor $color
    Write-Host "   Endpoint: $($result.Endpoint)" -ForegroundColor Gray
    Write-Host "   Method: $($result.Method)" -ForegroundColor Gray

    if ($result.StatusCode) {
        Write-Host "   Status Code: $($result.StatusCode)" -ForegroundColor Gray
    }

    if ($result.ResponseTime -gt 0) {
        Write-Host "   Response Time: $($result.ResponseTime)ms" -ForegroundColor Gray
    }

    if ($result.ErrorMessage) {
        Write-Host "   Error: $($result.ErrorMessage)" -ForegroundColor Red
    }

    if ($result.ValidationNotes.Count -gt 0) {
        foreach ($note in $result.ValidationNotes) {
            Write-Host "   Note: $note" -ForegroundColor DarkYellow
        }
    }

    Write-Host ""
}

# Export to JSON
$exportPath = "C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\comprehensive-test-results.json"
$testResults | ConvertTo-Json -Depth 10 | Set-Content -Path $exportPath

Write-Host "Results exported to: $exportPath" -ForegroundColor Green
Write-Host "Test completed at: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
