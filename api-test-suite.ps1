#!/usr/bin/env pwsh
<#
.SYNOPSIS
Comprehensive test suite for TrueCommerce API endpoints
.DESCRIPTION
Tests all API endpoints with various scenarios including valid data, edge cases, and error handling
#>

$baseUrl = "http://127.0.0.1:5097"
$results = @()
$timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"

function Test-Endpoint {
    param(
        [string]$Name,
        [string]$Method,
        [string]$Endpoint,
        [object]$Body = $null,
        [hashtable]$Headers = @{},
        [string]$Description = ""
    )

    $result = [PSCustomObject]@{
        Name = $Name
        Endpoint = $Endpoint
        Method = $Method
        Description = $Description
        StatusCode = $null
        Status = "PENDING"
        ResponseTime = 0
        ResponseSize = 0
        ErrorMessage = $null
        Response = $null
        ValidationNotes = @()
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

        if ($Headers.Count -gt 0) {
            $params['Headers'] = $Headers
        }

        if ($Body) {
            $params['Body'] = $Body | ConvertTo-Json -Depth 10
        }

        $response = Invoke-WebRequest @params
        $stopwatch.Stop()

        $result.StatusCode = $response.StatusCode
        $result.ResponseTime = $stopwatch.ElapsedMilliseconds
        $result.ResponseSize = $response.Content.Length

        try {
            $result.Response = $response.Content | ConvertFrom-Json
        } catch {
            $result.Response = $response.Content
        }

        # Validate status code
        if ($response.StatusCode -in @(200, 201, 204, 400, 401, 404, 500)) {
            $result.Status = "PASS"
        } else {
            $result.Status = "FAIL"
            $result.ValidationNotes += "Unexpected status code: $($response.StatusCode)"
        }

    } catch {
        $result.StatusCode = $_.Exception.Response.StatusCode.Value__
        $result.Status = "FAIL"
        $result.ErrorMessage = $_.Exception.Message

        try {
            $errorContent = $_.Exception.Response.Content.ReadAsStream()
            $reader = [System.IO.StreamReader]::new($errorContent)
            $result.Response = $reader.ReadToEnd() | ConvertFrom-Json -ErrorAction SilentlyContinue
            $reader.Dispose()
        } catch { }
    }

    return $result
}

function Format-TestResult {
    param($result)
    $statusSymbol = if ($result.Status -eq "PASS") { "✅" } else { "❌" }
    return @{
        Symbol = $statusSymbol
        Status = $result.Status
        Result = $result
    }
}

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "TrueCommerce API Test Suite" -ForegroundColor Cyan
Write-Host "Base URL: $baseUrl" -ForegroundColor Cyan
Write-Host "Start Time: $timestamp" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

# ============ HEALTH CHECK ============
Write-Host "Testing: Health Check" -ForegroundColor Yellow
$r1 = Test-Endpoint -Name "Health Check" -Method "GET" -Endpoint "/health" -Description "API health status"
$results += $r1

# ============ OPERATIONAL ENDPOINTS ============
Write-Host "Testing: Operational Endpoints" -ForegroundColor Yellow

# GET /operational/partners
$r2 = Test-Endpoint -Name "Get Partners" -Method "GET" -Endpoint "/operational/partners" -Description "List all partners"
$results += $r2

# GET /operational/anomalies
$r3 = Test-Endpoint -Name "Get Anomalies" -Method "GET" -Endpoint "/operational/anomalies" -Description "List all anomalies"
$results += $r3

# GET /operational/anomalies with query parameters
$r3b = Test-Endpoint -Name "Get Anomalies (Filtered)" -Method "GET" -Endpoint "/operational/anomalies?status=open" -Description "List anomalies with status filter"
$results += $r3b

# GET /operational/events
$r4 = Test-Endpoint -Name "Get Events" -Method "GET" -Endpoint "/operational/events" -Description "List all events"
$results += $r4

# GET /operational/events with pagination
$r4b = Test-Endpoint -Name "Get Events (Paginated)" -Method "GET" -Endpoint "/operational/events?skip=0&take=10" -Description "List events with pagination"
$results += $r4b

# GET /operational/stats
$r5 = Test-Endpoint -Name "Get Dashboard Stats" -Method "GET" -Endpoint "/operational/stats" -Description "Dashboard statistics"
$results += $r5

# GET /operational/triage-history
$r6 = Test-Endpoint -Name "Get Triage History" -Method "GET" -Endpoint "/operational/triage-history" -Description "Historical triage actions"
$results += $r6

# GET /operational/resolution-history
$r7 = Test-Endpoint -Name "Get Resolution History" -Method "GET" -Endpoint "/operational/resolution-history" -Description "Historical resolution actions"
$results += $r7

# ============ EVENT TRIAGE ============
Write-Host "Testing: Event Triage" -ForegroundColor Yellow

# First, get an event to triage
$events = $r4.Response
if ($events -and $events.Count -gt 0) {
    $eventId = if ($events -is [array]) { $events[0].id } else { $events.id }

    if ($eventId) {
        # POST /events/triage - Valid
        $triageBody = @{
            eventIds = @($eventId)
            action = "ACKNOWLEDGE"
            notes = "Test triage"
        }
        $r8 = Test-Endpoint -Name "Triage Event" -Method "POST" -Endpoint "/events/triage" -Body $triageBody -Description "Acknowledge event"
        $results += $r8

        # POST /events/triage - Invalid action
        $triageBodyBad = @{
            eventIds = @($eventId)
            action = "INVALID_ACTION"
            notes = "Test"
        }
        $r8b = Test-Endpoint -Name "Triage Event (Invalid Action)" -Method "POST" -Endpoint "/events/triage" -Body $triageBodyBad -Description "Attempt with invalid action"
        $results += $r8b
    }
} else {
    $r8 = [PSCustomObject]@{
        Name = "Triage Event"
        Status = "SKIP"
        ValidationNotes = @("No events available to triage")
    }
    $results += $r8
}

# ============ ANOMALY RESOLUTION ============
Write-Host "Testing: Anomaly Resolution" -ForegroundColor Yellow

# First, get an anomaly to resolve
$anomalies = $r3.Response
if ($anomalies -and $anomalies.Count -gt 0) {
    $anomalyId = if ($anomalies -is [array]) { $anomalies[0].id } else { $anomalies.id }

    if ($anomalyId) {
        # POST /anomalies/resolve - Valid
        $resolveBody = @{
            anomalyIds = @($anomalyId)
            resolution = "ACKNOWLEDGED"
            notes = "Test resolution"
        }
        $r9 = Test-Endpoint -Name "Resolve Anomaly" -Method "POST" -Endpoint "/anomalies/resolve" -Body $resolveBody -Description "Acknowledge anomaly"
        $results += $r9

        # POST /anomalies/resolve - Invalid resolution
        $resolveBodyBad = @{
            anomalyIds = @($anomalyId)
            resolution = "INVALID_RESOLUTION"
            notes = "Test"
        }
        $r9b = Test-Endpoint -Name "Resolve Anomaly (Invalid Resolution)" -Method "POST" -Endpoint "/anomalies/resolve" -Body $resolveBodyBad -Description "Attempt with invalid resolution"
        $results += $r9b
    }
} else {
    $r9 = [PSCustomObject]@{
        Name = "Resolve Anomaly"
        Status = "SKIP"
        ValidationNotes = @("No anomalies available to resolve")
    }
    $results += $r9
}

# ============ SYSTEM LOGS ============
Write-Host "Testing: System Logs" -ForegroundColor Yellow

# GET /system/logs
$r10 = Test-Endpoint -Name "Get Logs" -Method "GET" -Endpoint "/system/logs" -Description "System logs"
$results += $r10

# GET /system/logs with pagination
$r10b = Test-Endpoint -Name "Get Logs (Paginated)" -Method "GET" -Endpoint "/system/logs?skip=0&take=50" -Description "System logs with pagination"
$results += $r10b

# ============ ADMIN ENDPOINTS ============
Write-Host "Testing: Admin Endpoints" -ForegroundColor Yellow

# POST /admin/generate-events
$genEventsBody = @{
    count = 5
    partnerId = "TEST_PARTNER"
}
$r11 = Test-Endpoint -Name "Generate Events" -Method "POST" -Endpoint "/admin/generate-events" -Body $genEventsBody -Description "Generate test events"
$results += $r11

# POST /admin/generate-events - Invalid count
$genEventsBodyBad = @{
    count = -1
    partnerId = "TEST_PARTNER"
}
$r11b = Test-Endpoint -Name "Generate Events (Invalid Count)" -Method "POST" -Endpoint "/admin/generate-events" -Body $genEventsBodyBad -Description "Attempt with invalid count"
$results += $r11b

# POST /admin/clear-data
$r12 = Test-Endpoint -Name "Clear Data" -Method "POST" -Endpoint "/admin/clear-data" -Body @{} -Description "Clear all data"
$results += $r12

# POST /admin/reset-data
$r13 = Test-Endpoint -Name "Reset Data" -Method "POST" -Endpoint "/admin/reset-data" -Body @{} -Description "Reset to initial state"
$results += $r13

# ============ EDGE CASES & ERROR SCENARIOS ============
Write-Host "Testing: Edge Cases & Error Scenarios" -ForegroundColor Yellow

# Invalid endpoint
$r14 = Test-Endpoint -Name "Invalid Endpoint" -Method "GET" -Endpoint "/invalid/endpoint" -Description "Non-existent endpoint"
$results += $r14

# POST with no body where required
$r15 = Test-Endpoint -Name "POST Empty Body" -Method "POST" -Endpoint "/events/triage" -Body $null -Description "POST without required body"
$results += $r15

# ============ SUMMARY ============
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Test Results Summary" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

$passCount = ($results | Where-Object { $_.Status -eq "PASS" }).Count
$failCount = ($results | Where-Object { $_.Status -eq "FAIL" }).Count
$skipCount = ($results | Where-Object { $_.Status -eq "SKIP" }).Count
$totalCount = $results.Count

Write-Host "Total Tests: $totalCount" -ForegroundColor White
Write-Host "Passed: $passCount" -ForegroundColor Green
Write-Host "Failed: $failCount" -ForegroundColor Red
Write-Host "Skipped: $skipCount" -ForegroundColor Yellow

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Detailed Results" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

foreach ($result in $results) {
    $statusSymbol = if ($result.Status -eq "PASS") { "✅" } elseif ($result.Status -eq "FAIL") { "❌" } else { "⏭️" }

    $color = if ($result.Status -eq "PASS") { "Green" } elseif ($result.Status -eq "FAIL") { "Red" } else { "Yellow" }
    Write-Host "$statusSymbol [$($result.Status)] $($result.Name)" -ForegroundColor $color

    Write-Host "   Endpoint: $($result.Endpoint)" -ForegroundColor Gray
    Write-Host "   Method: $($result.Method)" -ForegroundColor Gray
    Write-Host "   Description: $($result.Description)" -ForegroundColor Gray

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
        Write-Host "   Notes:" -ForegroundColor Gray
        foreach ($note in $result.ValidationNotes) {
            Write-Host "     - $note" -ForegroundColor Gray
        }
    }

    Write-Host ""
}

# Export detailed results to JSON
$exportPath = "C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\test-results.json"
$results | ConvertTo-Json -Depth 10 | Set-Content -Path $exportPath

Write-Host "Detailed results exported to: $exportPath" -ForegroundColor Green
Write-Host "`nTest suite completed at: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
