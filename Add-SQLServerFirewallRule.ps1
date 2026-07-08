#Requires -RunAsAdministrator
<#
.SYNOPSIS
Add Windows Firewall rule for SQL Server TCP port 1433
.DESCRIPTION
Creates firewall rules to allow inbound connections to SQL Server on port 1433.
This is necessary for Docker containers to connect to the local SQL Server instance.
.NOTES
Must run as Administrator
#>

Write-Host "SQL Server Firewall Configuration Script" -ForegroundColor Cyan
Write-Host "=" * 70
Write-Host ""

# Verify running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole] 'Administrator')
if (-not $isAdmin) {
    Write-Host "ERROR: This script must be run as Administrator!" -ForegroundColor Red
    exit 1
}

Write-Host "Running as: $(whoami)" -ForegroundColor Green
Write-Host ""

# Step 1: Check existing rules
Write-Host "Step 1: Checking for existing firewall rules..." -ForegroundColor Yellow
Write-Host "-" * 70

$inboundRule = Get-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Inbound)" -ErrorAction SilentlyContinue
$outboundRule = Get-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Outbound)" -ErrorAction SilentlyContinue

if ($inboundRule) {
    Write-Host "✓ Inbound rule already exists" -ForegroundColor Green
} else {
    Write-Host "✗ Inbound rule not found - will create" -ForegroundColor Yellow
}

if ($outboundRule) {
    Write-Host "✓ Outbound rule already exists" -ForegroundColor Green
} else {
    Write-Host "✗ Outbound rule not found - will create" -ForegroundColor Yellow
}

# Step 2: Add inbound rule
Write-Host ""
Write-Host "Step 2: Adding inbound firewall rule for port 1433..." -ForegroundColor Yellow
Write-Host "-" * 70

if (-not $inboundRule) {
    try {
        New-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Inbound)" `
            -Direction Inbound `
            -Action Allow `
            -Protocol TCP `
            -LocalPort 1433 `
            -RemoteAddress Any `
            -Group "SQL Server" `
            -Profile Any `
            -ErrorAction Stop | Out-Null
        Write-Host "✓ Inbound rule created" -ForegroundColor Green
    } catch {
        Write-Host "✗ Failed to create inbound rule: $_" -ForegroundColor Red
        exit 1
    }
} else {
    Write-Host "✓ Inbound rule already exists, enabling..." -ForegroundColor Green
    try {
        Enable-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Inbound)" -ErrorAction Stop
    } catch {
        Write-Host "⚠ Warning: Could not enable rule: $_" -ForegroundColor Yellow
    }
}

# Step 3: Add outbound rule
Write-Host ""
Write-Host "Step 3: Adding outbound firewall rule for port 1433..." -ForegroundColor Yellow
Write-Host "-" * 70

if (-not $outboundRule) {
    try {
        New-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Outbound)" `
            -Direction Outbound `
            -Action Allow `
            -Protocol TCP `
            -LocalPort 1433 `
            -RemoteAddress Any `
            -Group "SQL Server" `
            -Profile Any `
            -ErrorAction Stop | Out-Null
        Write-Host "✓ Outbound rule created" -ForegroundColor Green
    } catch {
        Write-Host "✗ Failed to create outbound rule: $_" -ForegroundColor Red
        exit 1
    }
} else {
    Write-Host "✓ Outbound rule already exists, enabling..." -ForegroundColor Green
    try {
        Enable-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Outbound)" -ErrorAction Stop
    } catch {
        Write-Host "⚠ Warning: Could not enable rule: $_" -ForegroundColor Yellow
    }
}

# Step 4: Verify rules are enabled
Write-Host ""
Write-Host "Step 4: Verifying firewall rules..." -ForegroundColor Yellow
Write-Host "-" * 70

$inboundFinal = Get-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Inbound)" -ErrorAction SilentlyContinue
$outboundFinal = Get-NetFirewallRule -DisplayName "SQL Server TCP Port 1433 (Outbound)" -ErrorAction SilentlyContinue

if ($inboundFinal) {
    Write-Host "Inbound Rule: $($inboundFinal.DisplayName) - Enabled: $($inboundFinal.Enabled)"
} else {
    Write-Host "✗ Inbound rule verification failed"
}

if ($outboundFinal) {
    Write-Host "Outbound Rule: $($outboundFinal.DisplayName) - Enabled: $($outboundFinal.Enabled)"
} else {
    Write-Host "✗ Outbound rule verification failed"
}

Write-Host ""
Write-Host "=" * 70
Write-Host "Firewall configuration complete!" -ForegroundColor Green
Write-Host ""
