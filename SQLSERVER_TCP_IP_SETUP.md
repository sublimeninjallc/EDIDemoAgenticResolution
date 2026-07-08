# SQL Server TCP/IP Configuration for Docker

## Current Status

| Component | Status | Details |
|-----------|--------|---------|
| SQL Server Service | **Running** | MSSQL$SQLEXPRESS01 is active |
| SQL Server Browser | **Stopped** | Needs to be started for named instance resolution |
| TCP/IP Protocol | **DISABLED** | Enabled = 0 in registry (needs to be enabled) |
| TCP Port | **Not Set** | Using dynamic ports (needs to be set to 1433) |
| Windows Firewall | **Enabled** | No existing rules for SQL Server/port 1433 |

## Problem

The Docker API container cannot connect to the local SQL Server instance at `SUBLIMENINJA\SQLEXPRESS01:1433` because:
1. TCP/IP protocol is disabled at the SQL Server level
2. Port 1433 is not explicitly configured
3. SQL Server Browser service is not running
4. Windows Firewall has no rules allowing port 1433

## Solution

You need to run two PowerShell scripts as Administrator. Follow the steps below:

### Step 1: Enable TCP/IP and Configure Port 1433

1. Right-click on **PowerShell** and select **Run as Administrator**
2. Navigate to the solution directory:
   ```powershell
   cd "C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution"
   ```

3. Run the TCP/IP configuration script:
   ```powershell
   .\Enable-SQLServerTCP-IP.ps1
   ```

4. The script will:
   - Enable the TCP/IP protocol
   - Set port to 1433
   - Clear dynamic port assignment
   - Start SQL Server Browser service
   - Restart SQL Server service
   - Test connectivity locally

**Expected Output:** All steps should show green checkmarks (✓)

### Step 2: Configure Windows Firewall

1. In the same Administrator PowerShell session, run:
   ```powershell
   .\Add-SQLServerFirewallRule.ps1
   ```

2. The script will:
   - Add inbound rule for port 1433
   - Add outbound rule for port 1433
   - Enable both rules

**Expected Output:** Rules should be created or already exist and enabled

### Step 3: Verify Configuration in SQL Server Configuration Manager (Optional)

You can verify the changes in the SQL Server Configuration Manager:

1. Open **SQL Server Configuration Manager** (search in Windows)
2. Navigate to: **SQL Server Network Configuration** → **Protocols for SQLEXPRESS01**
3. Verify **TCP/IP** is **Enabled**
4. Right-click **TCP/IP** → **Properties**
5. In the **IP Addresses** tab, scroll down to **IPAll**
6. Verify **TCP Port** = `1433` and **TCP Dynamic Ports** = empty

## Testing Connectivity

After running both scripts, test the connection:

### Test 1: Local Connection (Command Prompt)
```cmd
sqlcmd -S localhost,1433 -E
```
Or with IP:
```cmd
sqlcmd -S 127.0.0.1,1433 -E
```

If successful, you'll see the `1>` prompt. Type `exit` to close.

### Test 2: Named Instance (PowerShell)
```powershell
$conn = New-Object System.Data.SqlClient.SqlConnection
$conn.ConnectionString = "Server=SUBLIMENINJA\SQLEXPRESS01;Trusted_Connection=true;Connection Timeout=3"
$conn.Open()
Write-Host "Connected successfully!"
$conn.Close()
```

### Test 3: Docker Container Connection
From inside a Docker container:
```bash
sqlcmd -S host.docker.internal,1433 -E
```

Or using C#:
```csharp
var connectionString = "Server=host.docker.internal,1433;Trusted_Connection=true;";
using (var conn = new SqlConnection(connectionString))
{
    conn.Open();
    Console.WriteLine("Docker -> SQL Server connection successful!");
}
```

## Troubleshooting

### Issue: "Network or instance-specific error occurred"
- **Cause:** TCP/IP protocol not enabled or port 1433 not configured
- **Fix:** Re-run `Enable-SQLServerTCP-IP.ps1` and verify all steps completed

### Issue: "Connection timeout"
- **Cause:** Windows Firewall blocking port 1433
- **Fix:** Run `Add-SQLServerFirewallRule.ps1` to create firewall rules

### Issue: "Named Pipes Provider: Could not open a connection to SQL Server"
- **Cause:** SQL Server Browser service not running
- **Fix:** Script should have started it, but verify:
  ```powershell
  Get-Service -Name SQLBrowser | Select-Object Status
  ```

### Issue: "Login failed for user"
- **Cause:** Connection works but authentication issue (not TCP/IP related)
- **Fix:** Verify user has SQL Server login permissions

## Verification Checklist

After running both scripts, verify:

- [ ] SQL Server service is running: `Get-Service -Name 'MSSQL$SQLEXPRESS01'`
- [ ] SQL Server Browser is running: `Get-Service -Name 'SQLBrowser'`
- [ ] TCP/IP is enabled: Check in SQL Server Configuration Manager
- [ ] Port 1433 is listening: `netstat -ano | findstr 1433`
- [ ] Firewall rules exist: Check Windows Firewall with Advanced Security
- [ ] Local connection works: Run sqlcmd tests above
- [ ] Docker connection works: Test from container

## Important Notes

1. **Port 1433 must be available** - If SQL Server is already using a different port, you'll need to update connection strings
2. **SQL Server Browser is required** for named instance resolution (like `SUBLIMENINJA\SQLEXPRESS01`)
3. **Dynamic Ports must be disabled** when using static port 1433
4. **Trusted Connection (-E)** works on Windows - Docker may need SQL authentication for Linux containers
5. **host.docker.internal** is the DNS name to use from Docker Desktop containers to reach the host

## Registry Locations (Reference)

If you need to manually verify registry settings:

- **TCP/IP Enabled:**
  `HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp\Enabled`

- **TCP Port:**
  `HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp\IpAll\TcpPort`

- **Dynamic Ports:**
  `HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.SQLEXPRESS01\MSSQLServer\SuperSocketNetLib\Tcp\IpAll\TcpDynamicPorts`

## Next Steps

1. Run both PowerShell scripts as Administrator
2. Verify local connectivity works
3. Test Docker container connectivity
4. Update your API connection strings if needed:
   ```
   Server=host.docker.internal,1433;Trusted_Connection=true;
   ```

If issues persist after running these scripts, check:
- Event Viewer > Windows Logs > System (SQL Server errors)
- Event Viewer > Windows Logs > Application (SQL Server logs)
- `netstat -ano | findstr 1433` to verify port is listening
