#Requires -RunAsAdministrator
<#
.SYNOPSIS
Enable TCP/IP for SQL Server SQLEXPRESS01 and configure for Docker connectivity
.DESCRIPTION
This script:
1. Enables TCP/IP protocol (currently disabled)
2. Sets port to 1433
3. Starts SQL Server Browser service
4. Restarts SQL Server service to apply changes
.NOTES
Must run as Administrator
#>

Write-Host "SQL Server TCP/IP Configuration Script" -ForegroundColor Cyan
Write-Host "=" * 70
Write-Host ""

# Define paths
$tcpPath = 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp'
$tcpIpPath = 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp\IpAll'
$sqlServerService = 'MSSQL$SQLEXPRESS01'
$browserService = 'SQLBrowser'

# Verify running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole] 'Administrator')
if (-not $isAdmin) {
    Write-Host "ERROR: This script must be run as Administrator!" -ForegroundColor Red
    exit 1
}

Write-Host "Running as: $(whoami)" -ForegroundColor Green
Write-Host ""

# Step 1: Check current status
Write-Host "Step 1: Checking current TCP/IP configuration..." -ForegroundColor Yellow
Write-Host "-" * 70
$tcpStatus = Get-ItemProperty $tcpPath
$portStatus = Get-ItemProperty $tcpIpPath
Write-Host "TCP/IP Enabled: $($tcpStatus.Enabled) (0=disabled, 1=enabled)"
Write-Host "TCP Port: $(if([string]::IsNullOrEmpty($portStatus.TcpPort)) { 'Not set (using dynamic)' } else { $portStatus.TcpPort })"
Write-Host "Dynamic Ports: $($portStatus.TcpDynamicPorts)"
Write-Host ""

# Step 2: Enable TCP/IP
Write-Host "Step 2: Enabling TCP/IP protocol..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    Set-ItemProperty -Path $tcpPath -Name 'Enabled' -Value 1 -ErrorAction Stop
    Write-Host "✓ TCP/IP protocol enabled" -ForegroundColor Green
} catch {
    Write-Host "✗ Failed to enable TCP/IP: $_" -ForegroundColor Red
    exit 1
}

# Step 3: Configure port 1433
Write-Host ""
Write-Host "Step 3: Configuring port 1433..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    # Set static port
    Set-ItemProperty -Path $tcpIpPath -Name 'TcpPort' -Value '1433' -ErrorAction Stop
    Write-Host "✓ TCP Port set to 1433" -ForegroundColor Green

    # Clear dynamic ports
    Set-ItemProperty -Path $tcpIpPath -Name 'TcpDynamicPorts' -Value '' -ErrorAction Stop
    Write-Host "✓ Dynamic ports disabled" -ForegroundColor Green
} catch {
    Write-Host "✗ Failed to configure port: $_" -ForegroundColor Red
    exit 1
}

# Step 4: Start SQL Server Browser
Write-Host ""
Write-Host "Step 4: Starting SQL Server Browser service..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $browserStatus = Get-Service -Name $browserService -ErrorAction SilentlyContinue
    if ($browserStatus.Status -ne 'Running') {
        Start-Service -Name $browserService -ErrorAction Stop
        Start-Sleep -Seconds 2
        Write-Host "✓ SQL Server Browser started" -ForegroundColor Green
    } else {
        Write-Host "✓ SQL Server Browser already running" -ForegroundColor Green
    }
} catch {
    Write-Host "⚠ Warning: Could not start SQL Server Browser: $_" -ForegroundColor Yellow
}

# Step 5: Restart SQL Server service
Write-Host ""
Write-Host "Step 5: Restarting SQL Server service..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    Write-Host "Stopping $sqlServerService..."
    Stop-Service -Name $sqlServerService -ErrorAction Stop
    Start-Sleep -Seconds 3

    Write-Host "Starting $sqlServerService..."
    Start-Service -Name $sqlServerService -ErrorAction Stop
    Start-Sleep -Seconds 3

    Write-Host "✓ SQL Server service restarted" -ForegroundColor Green
} catch {
    Write-Host "✗ Failed to restart SQL Server: $_" -ForegroundColor Red
    exit 1
}

# Step 6: Verify configuration
Write-Host ""
Write-Host "Step 6: Verifying configuration..." -ForegroundColor Yellow
Write-Host "-" * 70
$tcpStatusFinal = Get-ItemProperty $tcpPath
$portStatusFinal = Get-ItemProperty $tcpIpPath
Write-Host "TCP/IP Enabled: $($tcpStatusFinal.Enabled)"
Write-Host "TCP Port: $($portStatusFinal.TcpPort)"
Write-Host "Dynamic Ports: $(if([string]::IsNullOrEmpty($portStatusFinal.TcpDynamicPorts)) { '(empty)' } else { $portStatusFinal.TcpDynamicPorts })"

# Step 7: Test connectivity
Write-Host ""
Write-Host "Step 7: Testing SQL Server connectivity..." -ForegroundColor Yellow
Write-Host "-" * 70

# Test 1: localhost
Write-Host "Test 1: Connecting to localhost,1433..."
try {
    $conn = New-Object System.Data.SqlClient.SqlConnection
    $conn.ConnectionString = "Server=localhost,1433;Trusted_Connection=true;Connection Timeout=3"
    $conn.Open()
    $conn.Close()
    Write-Host "✓ Successfully connected to localhost,1433" -ForegroundColor Green
} catch {
    Write-Host "✗ Failed to connect to localhost,1433: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 2: 127.0.0.1
Write-Host ""
Write-Host "Test 2: Connecting to 127.0.0.1,1433..."
try {
    $conn = New-Object System.Data.SqlClient.SqlConnection
    $conn.ConnectionString = "Server=127.0.0.1,1433;Trusted_Connection=true;Connection Timeout=3"
    $conn.Open()
    $conn.Close()
    Write-Host "✓ Successfully connected to 127.0.0.1,1433" -ForegroundColor Green
} catch {
    Write-Host "✗ Failed to connect to 127.0.0.1,1433: $($_.Exception.Message)" -ForegroundColor Red
}

# Test 3: Named instance
Write-Host ""
Write-Host "Test 3: Connecting to SUBLIMENINJA\SQLEXPRESS01..."
try {
    $conn = New-Object System.Data.SqlClient.SqlConnection
    $conn.ConnectionString = "Server=SUBLIMENINJA\SQLEXPRESS01;Trusted_Connection=true;Connection Timeout=3"
    $conn.Open()
    $conn.Close()
    Write-Host "✓ Successfully connected to SUBLIMENINJA\SQLEXPRESS01" -ForegroundColor Green
} catch {
    Write-Host "✗ Failed to connect to SUBLIMENINJA\SQLEXPRESS01: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "=" * 70
Write-Host "Configuration complete!" -ForegroundColor Green
Write-Host ""
Write-Host "NEXT STEPS:" -ForegroundColor Cyan
Write-Host "1. Test Docker container connection with:"
Write-Host "   sqlcmd -S host.docker.internal,1433 -E"
Write-Host ""
Write-Host "2. If Docker connection fails, check:"
Write-Host "   - Windows Firewall: Allow port 1433 through firewall"
Write-Host "   - netstat -ano | findstr 1433 (should show SQL Server listening)"
Write-Host ""
