#!/usr/bin/env pwsh
<#
.SYNOPSIS
Validate API response structures and data types
#>

$baseUrl = "http://127.0.0.1:5097"
$validations = @()

function Validate-Response {
    param(
        [string]$Name,
        [string]$Endpoint,
        [scriptblock]$ValidationScript,
        [string]$Description = ""
    )

    $validation = [PSCustomObject]@{
        Name = $Name
        Endpoint = $Endpoint
        Description = $Description
        Status = "UNKNOWN"
        Issues = @()
        Details = ""
    }

    try {
        $uri = "$baseUrl$Endpoint"
        $response = Invoke-WebRequest -Uri $uri -Method Get -ErrorAction Stop
        $data = $response.Content | ConvertFrom-Json

        # Run validation script
        $result = & $ValidationScript $data

        if ($result.Valid -eq $true) {
            $validation.Status = "PASS"
            $validation.Details = $result.Details
        } else {
            $validation.Status = "FAIL"
            $validation.Issues = $result.Issues
            $validation.Details = $result.Details
        }

    } catch {
        $validation.Status = "ERROR"
        $validation.Issues += $_.Exception.Message
    }

    return $validation
}

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "API Response Structure & Type Validation" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

# ============ HEALTH CHECK ============
Write-Host "[1/8] Validating /health response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/health" -Endpoint "/health" `
    -Description "Health check response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        # Check for expected fields
        if ($null -eq $data.Status) {
            $issues += "Missing 'Status' field"
            $valid = $false
        } else {
            $details += "Status: $($data.Status)`n"
        }

        if ($null -eq $data.Timestamp -and $null -eq $data.timestamp) {
            $details += "No timestamp field detected`n"
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ PARTNERS ============
Write-Host "[2/8] Validating /operational/partners response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/operational/partners" -Endpoint "/operational/partners" `
    -Description "Partners list response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        if ($data -isnot [array]) {
            if ($null -eq $data) {
                $issues += "Response is null, expected array"
                $valid = $false
            } else {
                $details += "Response is single object (may be intentional), type: $($data.GetType().Name)`n"
            }
        } else {
            $details += "Response is array with $($data.Count) items`n"

            if ($data.Count -gt 0) {
                $partner = $data[0]
                $expectedFields = @("Id", "PartnerId", "Name", "Email", "Status")
                foreach ($field in $expectedFields) {
                    if ($null -eq $partner.$field) {
                        $details += "  First item missing field: $field`n"
                    }
                }

                # Check data types
                if ($partner.Id -is [string]) {
                    $details += "  Id is string (UUID format): $($partner.Id)`n"
                } else {
                    $issues += "  Id is not string, got $($partner.Id.GetType().Name)"
                    $valid = $false
                }
            }
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ EVENTS ============
Write-Host "[3/8] Validating /operational/events response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/operational/events" -Endpoint "/operational/events" `
    -Description "Events list response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        if ($data -isnot [array]) {
            $issues += "Response is not array"
            $valid = $false
        } else {
            $details += "Response is array with $($data.Count) items`n"

            if ($data.Count -gt 0) {
                $event = $data[0]
                $expectedFields = @("Id", "PartnerId", "EventType", "SourceSystem", "Classification", "ObservedAtUtc", "ReceivedAtUtc")

                $details += "Sample event fields:`n"
                foreach ($field in $expectedFields) {
                    if ($null -ne $event.$field) {
                        $details += "  ✓ $field`n"
                    } else {
                        $issues += "Event missing field: $field"
                        $valid = $false
                    }
                }

                # Validate data types
                if ($event.Severity -is [int]) {
                    $details += "  Severity is int: $($event.Severity)`n"
                } elseif ($null -ne $event.Severity) {
                    $issues += "Severity has unexpected type: $($event.Severity.GetType().Name)"
                }
            }
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ ANOMALIES ============
Write-Host "[4/8] Validating /operational/anomalies response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/operational/anomalies" -Endpoint "/operational/anomalies" `
    -Description "Anomalies list response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        if ($data -isnot [array]) {
            $details += "Response is not array, type: $($data.GetType().Name)`n"
        } else {
            $details += "Response is array with $($data.Count) items`n"

            if ($data.Count -gt 0) {
                $anomaly = $data[0]
                $details += "Sample anomaly has fields:`n"
                $anomaly | Get-Member -MemberType NoteProperty | ForEach-Object {
                    $details += "  - $($_.Name)`n"
                }
            } else {
                $details += "Array is empty (may be normal state)`n"
            }
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ STATS ============
Write-Host "[5/8] Validating /operational/stats response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/operational/stats" -Endpoint "/operational/stats" `
    -Description "Dashboard stats response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        $expectedFields = @("TotalEvents", "TotalPartners", "PendingEvents", "ActiveAnomalies", "ResolvedCount")

        foreach ($field in $expectedFields) {
            if ($null -ne $data.$field) {
                $details += "$field`: $($data.$field)`n"

                # Check if numeric
                if ($data.$field -isnot [int] -and $data.$field -isnot [double]) {
                    $issues += "$field is not numeric, got $($data.$field.GetType().Name)"
                }
            } else {
                $details += "$field`: (not present)`n"
            }
        }

        return @{
            Valid = ($issues.Count -eq 0)
            Issues = $issues
            Details = $details
        }
    }

# ============ TRIAGE HISTORY ============
Write-Host "[6/8] Validating /operational/triage-history response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/operational/triage-history" -Endpoint "/operational/triage-history" `
    -Description "Triage history response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        if ($data -is [array]) {
            $details += "Response is array with $($data.Count) items`n"

            if ($data.Count -gt 0) {
                $item = $data[0]
                $details += "Sample triage history item fields:`n"
                $item | Get-Member -MemberType NoteProperty | ForEach-Object {
                    $details += "  - $($_.Name)`n"
                }
            }
        } else {
            $details += "Response is object, type: $($data.GetType().Name)`n"
            $data | Get-Member -MemberType NoteProperty | ForEach-Object {
                $details += "  - $($_.Name)`n"
            }
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ RESOLUTION HISTORY ============
Write-Host "[7/8] Validating /operational/resolution-history response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/operational/resolution-history" -Endpoint "/operational/resolution-history" `
    -Description "Resolution history response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        if ($data -is [array]) {
            $details += "Response is array with $($data.Count) items`n"

            if ($data.Count -gt 0) {
                $item = $data[0]
                $details += "Sample resolution history item fields:`n"
                $item | Get-Member -MemberType NoteProperty | ForEach-Object {
                    $details += "  - $($_.Name)`n"
                }
            }
        } else {
            $details += "Response is object, type: $($data.GetType().Name)`n"
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ SYSTEM LOGS ============
Write-Host "[8/8] Validating /system/logs response..." -ForegroundColor Gray
$validations += Validate-Response -Name "/system/logs" -Endpoint "/system/logs" `
    -Description "System logs response" `
    -ValidationScript {
        param($data)
        $valid = $true
        $issues = @()
        $details = ""

        if ($data -is [array]) {
            $details += "Response is array with $($data.Count) items`n"

            if ($data.Count -gt 0) {
                $log = $data[0]
                $expectedFields = @("Timestamp", "Level", "Message", "Logger")

                foreach ($field in $expectedFields) {
                    if ($null -ne $log.$field) {
                        $details += "  ✓ $field`: $($log.$field)`n"
                    }
                }
            }
        } else {
            $details += "Response type: $($data.GetType().Name)`n"
        }

        return @{
            Valid = $valid
            Issues = $issues
            Details = $details
        }
    }

# ============ DISPLAY RESULTS ============
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "Validation Results" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

$passCount = 0
$failCount = 0

foreach ($validation in $validations) {
    if ($validation.Status -eq "PASS") {
        $passCount++
        $symbol = "✅"
        $color = "Green"
    } elseif ($validation.Status -eq "FAIL") {
        $failCount++
        $symbol = "❌"
        $color = "Red"
    } else {
        $symbol = "❓"
        $color = "Yellow"
    }

    Write-Host "$symbol [$($validation.Status)] $($validation.Name)" -ForegroundColor $color
    Write-Host "   $($validation.Description)" -ForegroundColor Gray

    if ($validation.Details) {
        Write-Host "   Details:" -ForegroundColor Gray
        $validation.Details -split "`n" | Where-Object { $_ } | ForEach-Object {
            Write-Host "     $_" -ForegroundColor DarkGray
        }
    }

    if ($validation.Issues.Count -gt 0) {
        Write-Host "   Issues:" -ForegroundColor Red
        $validation.Issues | ForEach-Object {
            Write-Host "     - $_" -ForegroundColor Red
        }
    }

    Write-Host ""
}

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Summary: $passCount passed, $failCount failed" -ForegroundColor Cyan
Write-Host "========================================`n" -ForegroundColor Cyan

# Export validation results
$exportPath = "C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\response-validation-results.json"
$validations | ConvertTo-Json -Depth 10 | Set-Content -Path $exportPath

Write-Host "Validation results exported to: $exportPath`n" -ForegroundColor Green
