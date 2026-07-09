#!/usr/bin/env pwsh
<#
.SYNOPSIS
Diagnostic script to investigate API failures
#>

$baseUrl = "http://127.0.0.1:5097"

Write-Host "`n=== DIAGNOSTIC: Investigating POST Endpoint Failures ===" -ForegroundColor Cyan

# First get real event and anomaly IDs
Write-Host "`nStep 1: Fetching real event and anomaly IDs..." -ForegroundColor Yellow

try {
    $eventsResp = Invoke-WebRequest -Uri "$baseUrl/operational/events" -Method Get -ErrorAction Stop
    $events = $eventsResp.Content | ConvertFrom-Json
    Write-Host "Events Response:" -ForegroundColor White
    $events | ConvertTo-Json -Depth 3 | Write-Host

    if ($events -and $events.Count -gt 0) {
        $eventId = if ($events -is [array]) { $events[0].id } else { $events.id }
        Write-Host "`nUsing Event ID: $eventId" -ForegroundColor Green
    }
} catch {
    Write-Host "Error fetching events: $_" -ForegroundColor Red
}

try {
    $anomaliesResp = Invoke-WebRequest -Uri "$baseUrl/operational/anomalies" -Method Get -ErrorAction Stop
    $anomalies = $anomaliesResp.Content | ConvertFrom-Json
    Write-Host "`nAnomalies Response:" -ForegroundColor White
    $anomalies | ConvertTo-Json -Depth 3 | Write-Host

    if ($anomalies -and $anomalies.Count -gt 0) {
        $anomalyId = if ($anomalies -is [array]) { $anomalies[0].id } else { $anomalies.id }
        Write-Host "`nUsing Anomaly ID: $anomalyId" -ForegroundColor Green
    }
} catch {
    Write-Host "Error fetching anomalies: $_" -ForegroundColor Red
}

# Test /events/triage with proper structure
Write-Host "`n=== Testing /events/triage ===" -ForegroundColor Yellow

if ($eventId) {
    # Try different body formats
    $testBodies = @(
        @{ eventIds = @($eventId); action = "ACKNOWLEDGE"; notes = "Test" },
        @{ eventId = $eventId; action = "ACKNOWLEDGE"; notes = "Test" },
        @{ ids = @($eventId); action = "ACKNOWLEDGE"; notes = "Test" }
    )

    for ($i = 0; $i -lt $testBodies.Count; $i++) {
        $body = $testBodies[$i]
        Write-Host "`nAttempt $($i+1): " -ForegroundColor Cyan
        Write-Host "Body: $($body | ConvertTo-Json)" -ForegroundColor Gray

        try {
            $response = Invoke-WebRequest -Uri "$baseUrl/events/triage" -Method Post `
                -Body ($body | ConvertTo-Json -Depth 10) `
                -ContentType "application/json" `
                -ErrorAction Stop

            Write-Host "✅ Success: Status $($response.StatusCode)" -ForegroundColor Green
            Write-Host "Response: $($response.Content)" -ForegroundColor Gray
        } catch {
            $statusCode = $_.Exception.Response.StatusCode.Value__
            Write-Host "❌ Failed: Status $statusCode" -ForegroundColor Red

            try {
                $errorStream = $_.Exception.Response.GetResponseStream()
                $reader = [System.IO.StreamReader]::new($errorStream)
                $errorBody = $reader.ReadToEnd()
                $reader.Dispose()
                Write-Host "Error Response: $errorBody" -ForegroundColor Red
            } catch { }
        }
    }
} else {
    Write-Host "No event ID available" -ForegroundColor Red
}

# Test /anomalies/resolve with proper structure
Write-Host "`n=== Testing /anomalies/resolve ===" -ForegroundColor Yellow

if ($anomalyId) {
    $testBodies = @(
        @{ anomalyIds = @($anomalyId); resolution = "ACKNOWLEDGED"; notes = "Test" },
        @{ anomalyId = $anomalyId; resolution = "ACKNOWLEDGED"; notes = "Test" },
        @{ ids = @($anomalyId); resolution = "ACKNOWLEDGED"; notes = "Test" }
    )

    for ($i = 0; $i -lt $testBodies.Count; $i++) {
        $body = $testBodies[$i]
        Write-Host "`nAttempt $($i+1): " -ForegroundColor Cyan
        Write-Host "Body: $($body | ConvertTo-Json)" -ForegroundColor Gray

        try {
            $response = Invoke-WebRequest -Uri "$baseUrl/anomalies/resolve" -Method Post `
                -Body ($body | ConvertTo-Json -Depth 10) `
                -ContentType "application/json" `
                -ErrorAction Stop

            Write-Host "✅ Success: Status $($response.StatusCode)" -ForegroundColor Green
            Write-Host "Response: $($response.Content)" -ForegroundColor Gray
        } catch {
            $statusCode = $_.Exception.Response.StatusCode.Value__
            Write-Host "❌ Failed: Status $statusCode" -ForegroundColor Red

            try {
                $errorStream = $_.Exception.Response.GetResponseStream()
                $reader = [System.IO.StreamReader]::new($errorStream)
                $errorBody = $reader.ReadToEnd()
                $reader.Dispose()
                Write-Host "Error Response: $errorBody" -ForegroundColor Red
            } catch { }
        }
    }
} else {
    Write-Host "No anomaly ID available" -ForegroundColor Red
}

# Check API documentation or swagger
Write-Host "`n=== Checking for Swagger/OpenAPI docs ===" -ForegroundColor Yellow

$swaggerUrls = @(
    "/swagger/v1/swagger.json",
    "/swagger.json",
    "/api/swagger.json",
    "/openapi.json"
)

foreach ($url in $swaggerUrls) {
    try {
        $response = Invoke-WebRequest -Uri "$baseUrl$url" -Method Get -ErrorAction Stop
        Write-Host "✅ Found Swagger at: $url" -ForegroundColor Green
        Write-Host "Sample endpoints:" -ForegroundColor Cyan
        $swagger = $response.Content | ConvertFrom-Json
        $swagger.paths | Get-Member -MemberType NoteProperty | Select-Object -First 10 | ForEach-Object {
            Write-Host "  - $($_.Name)" -ForegroundColor Gray
        }
        break
    } catch { }
}

Write-Host "`nDiagnostics complete" -ForegroundColor Cyan
