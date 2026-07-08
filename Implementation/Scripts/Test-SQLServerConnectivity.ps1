<#
.SYNOPSIS
Test SQL Server connectivity after TCP/IP configuration
.DESCRIPTION
Verifies that SQL Server is properly configured and accessible via TCP/IP on port 1433
.NOTES
Does NOT require Administrator privileges
#>

Write-Host "SQL Server Connectivity Test" -ForegroundColor Cyan
Write-Host "=" * 70
Write-Host ""

$allTestsPassed = $true

# Test 1: Service Status
Write-Host "Test 1: Checking SQL Server Service Status..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $sqlService = Get-Service -Name 'MSSQL$SQLEXPRESS01' -ErrorAction Stop
    if ($sqlService.Status -eq 'Running') {
        Write-Host "✓ SQL Server service is running" -ForegroundColor Green
    } else {
        Write-Host "✗ SQL Server service is NOT running (Status: $($sqlService.Status))" -ForegroundColor Red
        $allTestsPassed = $false
    }
} catch {
    Write-Host "✗ Could not check SQL Server service: $_" -ForegroundColor Red
    $allTestsPassed = $false
}

# Test 2: Browser Service Status
Write-Host ""
Write-Host "Test 2: Checking SQL Server Browser Service Status..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $browserService = Get-Service -Name 'SQLBrowser' -ErrorAction Stop
    if ($browserService.Status -eq 'Running') {
        Write-Host "✓ SQL Server Browser service is running" -ForegroundColor Green
    } else {
        Write-Host "⚠ SQL Server Browser is NOT running (Status: $($browserService.Status))" -ForegroundColor Yellow
        Write-Host "  Note: This may prevent named instance resolution" -ForegroundColor Yellow
    }
} catch {
    Write-Host "⚠ Could not check SQL Server Browser service: $_" -ForegroundColor Yellow
}

# Test 3: TCP/IP Protocol Status
Write-Host ""
Write-Host "Test 3: Checking TCP/IP Protocol Status..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $tcpPath = 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp'
    $tcpStatus = Get-ItemProperty $tcpPath -ErrorAction Stop

    if ($tcpStatus.Enabled -eq 1) {
        Write-Host "✓ TCP/IP protocol is enabled" -ForegroundColor Green
    } else {
        Write-Host "✗ TCP/IP protocol is DISABLED (Enabled=$($tcpStatus.Enabled))" -ForegroundColor Red
        $allTestsPassed = $false
    }
} catch {
    Write-Host "✗ Could not check TCP/IP status: $_" -ForegroundColor Red
    $allTestsPassed = $false
}

# Test 4: Port Configuration
Write-Host ""
Write-Host "Test 4: Checking Port Configuration..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $tcpIpPath = 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp\IpAll'
    $portStatus = Get-ItemProperty $tcpIpPath -ErrorAction Stop

    $tcpPort = $portStatus.TcpPort
    $dynamicPorts = $portStatus.TcpDynamicPorts

    if ($tcpPort -eq '1433') {
        Write-Host "✓ TCP Port is set to 1433" -ForegroundColor Green
    } elseif ([string]::IsNullOrEmpty($tcpPort)) {
        Write-Host "⚠ TCP Port is not set (using dynamic ports)" -ForegroundColor Yellow
        if ($dynamicPorts -eq '0' -or [string]::IsNullOrEmpty($dynamicPorts)) {
            Write-Host "✗ Dynamic ports are also not configured - SQL Server may not be listening" -ForegroundColor Red
            $allTestsPassed = $false
        } else {
            Write-Host "  SQL Server using dynamic port: $dynamicPorts" -ForegroundColor Yellow
        }
    } else {
        Write-Host "✓ TCP Port is set to: $tcpPort" -ForegroundColor Green
    }

    if ([string]::IsNullOrEmpty($dynamicPorts)) {
        Write-Host "✓ Dynamic ports are disabled (empty)" -ForegroundColor Green
    }
} catch {
    Write-Host "✗ Could not check port configuration: $_" -ForegroundColor Red
    $allTestsPassed = $false
}

# Test 5: Port Listening
Write-Host ""
Write-Host "Test 5: Checking if port 1433 is listening..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $netstat = netstat -ano -p TCP | Select-String ':1433'
    if ($netstat) {
        Write-Host "✓ Port 1433 is listening:" -ForegroundColor Green
        Write-Host $netstat
    } else {
        Write-Host "⚠ Port 1433 not found in netstat output" -ForegroundColor Yellow
        Write-Host "  This might indicate SQL Server is not listening on port 1433" -ForegroundColor Yellow
    }
} catch {
    Write-Host "⚠ Could not check netstat: $_" -ForegroundColor Yellow
}

# Test 6: Firewall Rules
Write-Host ""
Write-Host "Test 6: Checking Windows Firewall Rules..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $inboundRule = Get-NetFirewallRule -DisplayName "*SQL Server*1433*" -Direction Inbound -ErrorAction SilentlyContinue
    $outboundRule = Get-NetFirewallRule -DisplayName "*SQL Server*1433*" -Direction Outbound -ErrorAction SilentlyContinue

    if ($inboundRule) {
        if ($inboundRule.Enabled) {
            Write-Host "✓ Inbound firewall rule exists and is enabled" -ForegroundColor Green
        } else {
            Write-Host "⚠ Inbound firewall rule exists but is disabled" -ForegroundColor Yellow
        }
    } else {
        Write-Host "⚠ No inbound firewall rule found for port 1433" -ForegroundColor Yellow
    }

    if ($outboundRule) {
        if ($outboundRule.Enabled) {
            Write-Host "✓ Outbound firewall rule exists and is enabled" -ForegroundColor Green
        } else {
            Write-Host "⚠ Outbound firewall rule exists but is disabled" -ForegroundColor Yellow
        }
    } else {
        Write-Host "⚠ No outbound firewall rule found for port 1433" -ForegroundColor Yellow
    }
} catch {
    Write-Host "⚠ Could not check firewall rules: $_" -ForegroundColor Yellow
}

# Test 7: TCP Connection Test
Write-Host ""
Write-Host "Test 7: Testing TCP Connection to localhost:1433..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $tcpClient = New-Object System.Net.Sockets.TcpClient
    $tcpClient.ConnectAsync('localhost', 1433).Wait(3000)

    if ($tcpClient.Connected) {
        Write-Host "✓ TCP connection successful to localhost:1433" -ForegroundColor Green
        $tcpClient.Close()
    } else {
        Write-Host "✗ TCP connection failed (timeout)" -ForegroundColor Red
        $allTestsPassed = $false
    }
} catch {
    Write-Host "✗ TCP connection test failed: $($_.Exception.Message)" -ForegroundColor Red
    $allTestsPassed = $false
}

# Test 8: SQL Server Authentication Test
Write-Host ""
Write-Host "Test 8: Testing SQL Server Authentication (Trusted Connection)..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $conn = New-Object System.Data.SqlClient.SqlConnection
    $conn.ConnectionString = "Server=localhost,1433;Trusted_Connection=true;Connection Timeout=3"
    $conn.Open()

    $query = $conn.CreateCommand()
    $query.CommandText = "SELECT @@VERSION"
    $version = $query.ExecuteScalar()

    Write-Host "✓ SQL Server authentication successful!" -ForegroundColor Green
    Write-Host "  Version: $version" -ForegroundColor Gray

    $conn.Close()
} catch {
    Write-Host "✗ SQL Server authentication failed: $($_.Exception.Message)" -ForegroundColor Red
    $allTestsPassed = $false
}

# Test 9: Named Instance Connection
Write-Host ""
Write-Host "Test 9: Testing Named Instance Connection..." -ForegroundColor Yellow
Write-Host "-" * 70
try {
    $conn = New-Object System.Data.SqlClient.SqlConnection
    $conn.ConnectionString = "Server=SUBLIMENINJA\SQLEXPRESS01;Trusted_Connection=true;Connection Timeout=3"
    $conn.Open()

    $query = $conn.CreateCommand()
    $query.CommandText = "SELECT @@VERSION"
    $version = $query.ExecuteScalar()

    Write-Host "✓ Named instance connection successful!" -ForegroundColor Green
    Write-Host "  Server: SUBLIMENINJA\SQLEXPRESS01" -ForegroundColor Gray

    $conn.Close()
} catch {
    Write-Host "✗ Named instance connection failed: $($_.Exception.Message)" -ForegroundColor Red
    $allTestsPassed = $false
}

# Summary
Write-Host ""
Write-Host "=" * 70
if ($allTestsPassed) {
    Write-Host "ALL TESTS PASSED - SQL Server is ready for Docker connectivity!" -ForegroundColor Green
} else {
    Write-Host "SOME TESTS FAILED - Review output above for details" -ForegroundColor Yellow
}

Write-Host ""
Write-Host "Connection String for Docker:" -ForegroundColor Cyan
Write-Host "Server=host.docker.internal,1433;Trusted_Connection=true;" -ForegroundColor Gray
Write-Host ""
Write-Host "Connection String for Local Applications:" -ForegroundColor Cyan
Write-Host "Server=localhost,1433;Trusted_Connection=true;" -ForegroundColor Gray
Write-Host "OR" -ForegroundColor Gray
Write-Host "Server=SUBLIMENINJA\SQLEXPRESS01;Trusted_Connection=true;" -ForegroundColor Gray
Write-Host ""
