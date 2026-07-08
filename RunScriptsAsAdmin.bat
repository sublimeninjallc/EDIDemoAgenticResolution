@echo off
REM This batch file runs the SQL Server TCP/IP configuration scripts with admin privileges

setlocal enabledelayedexpansion

echo.
echo SQL Server TCP/IP Configuration
echo ================================
echo.
echo This script will:
echo   1. Enable TCP/IP protocol
echo   2. Set port to 1433
echo   3. Configure Windows Firewall
echo   4. Test connectivity
echo.
echo You will be prompted to allow Administrator access.
echo.
pause

cd /d "%~dp0"

echo.
echo Step 1/3: Running TCP/IP Configuration (requires Admin)...
powershell -Command "& {if (-not ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole] 'Administrator')) { Write-Host 'Please run as Administrator!'; exit 1 }} ; .\Enable-SQLServerTCP-IP.ps1"

if !ERRORLEVEL! neq 0 (
    echo.
    echo ERROR: TCP/IP configuration failed. Please run as Administrator.
    pause
    exit /b 1
)

echo.
echo Step 2/3: Running Firewall Configuration (requires Admin)...
powershell -Command "& {if (-not ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole] 'Administrator')) { Write-Host 'Please run as Administrator!'; exit 1 }} ; .\Add-SQLServerFirewallRule.ps1"

if !ERRORLEVEL! neq 0 (
    echo.
    echo WARNING: Firewall configuration may have had issues, but continuing...
)

echo.
echo Step 3/3: Running Connectivity Tests...
powershell -Command ".\Test-SQLServerConnectivity.ps1"

echo.
echo Configuration and testing complete!
echo.
pause
