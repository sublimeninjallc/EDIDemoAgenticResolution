# Local Deployment Guide - TrueCommerce Agentic Anomaly Resolution

## Overview
TrueCommerce is deployed locally on your development machine without Docker containerization. All services run natively using your local SQL Server instance.

## Prerequisites
- **SQL Server 2022 Express**: `SUBLIMENINJA\SQLEXPRESS` (Windows Authentication enabled)
- **.NET 8.0 SDK**: For running the API
- **Node.js 18+**: For running the React UI
- **Visual Studio Code** or **Visual Studio** (optional)

## Architecture
```
┌─────────────────────────────────────────────┐
│  React Dashboard (http://localhost:3000)    │
└────────────────────┬────────────────────────┘
                     │ API calls
┌────────────────────▼────────────────────────┐
│  .NET 8.0 API (http://localhost:5000)       │
│  - Event classification (LLM)               │
│  - Tool orchestration                       │
│  - Resolution tracking                      │
└────────────────────┬────────────────────────┘
                     │ Integrated Security
┌────────────────────▼────────────────────────┐
│  SQL Server 2022 Express (localhost)        │
│  Database: TrueCommerce                     │
│  Instance: SUBLIMENINJA\SQLEXPRESS          │
└─────────────────────────────────────────────┘
```

## Step 1: Verify SQL Server
Ensure SQL Server Express is running and database is created:

```powershell
# Check SQL Server service status
Get-Service MSSQL$SQLEXPRESS | Select-Object Status

# Create database if not exists
sqlcmd -S "SUBLIMENINJA\SQLEXPRESS" -E -Q "CREATE DATABASE TrueCommerce" 2>nul
```

## Step 2: Start the API

```bash
cd src/TrueCommerce.Api
dotnet run
```

**Expected output:**
```
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://[::]:5000
info: Microsoft.Hosting.Lifetime[0]
      Application started. Press Ctrl+C to shut down.
```

**Verify API is running:**
```bash
curl http://localhost:5000/health
# Response: {"Status":"Healthy","Service":"TrueCommerce.Api"}
```

## Step 3: Start the React UI

In a new terminal:
```bash
cd src/TrueCommerce.Web
npm install  # First time only
npm start
```

**Expected output:**
```
VITE v5.x.x  ready in xxx ms

➜  Local:   http://localhost:3000/
```

Open browser to: **http://localhost:3000**

## Step 4: Verify Full System

1. **Dashboard loads** → API and database connected ✅
2. **Click "Refresh"** → Synthetic events generated
3. **Check "Anomalies"** → Events classified by LLM
4. **Check "Logs"** → Full event pipeline visible

## Connection Details

### API
- **URL**: http://localhost:5000
- **Swagger Docs**: http://localhost:5000/swagger
- **Health Check**: http://localhost:5000/health

### Database
- **Server**: `SUBLIMENINJA\SQLEXPRESS`
- **Database**: `TrueCommerce`
- **Authentication**: Windows Integrated Security
- **Port**: 1433 (local only, not exposed to network)

### React Dashboard
- **URL**: http://localhost:3000
- **API Backend**: Automatically configured to http://localhost:5000

## Environment Configuration

### API Settings
File: `src/TrueCommerce.Api/appsettings.Development.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=SUBLIMENINJA\\SQLEXPRESS;Database=TrueCommerce;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "FoundryRuntimeOptions": {
    "FallbackMode": "Deterministic"
  }
}
```

### LLM Configuration (Optional)
To enable Azure OpenAI classification instead of rule-based:

```json
{
  "FoundryRuntimeOptions": {
    "Endpoint": "https://your-azure-instance.openai.azure.com/openai/v1",
    "Deployment": "gpt-4-mini",
    "TimeoutSeconds": 30,
    "FallbackMode": "Hybrid"
  }
}
```

## Running Tests

### Unit Tests
```bash
dotnet test tests/TrueCommerce.Api.Tests/
```

### Integration Tests
```bash
dotnet test tests/TrueCommerce.Api.Tests/ --filter "Integration"
```

### Test Coverage
```bash
dotnet test tests/TrueCommerce.Api.Tests/ /p:CollectCoverage=true /p:CoverageFormat=opencover
```

## Troubleshooting

| Issue | Solution |
|-------|----------|
| **SQL Server not found** | Verify service is running: `Get-Service MSSQL$SQLEXPRESS` |
| **Database access denied** | Check Windows authentication is enabled in SQL Server Configuration Manager |
| **API connection timeout** | Ensure SQL Server is listening on port 1433: `Test-Connection -ComputerName 127.0.0.1 -TCPPort 1433` |
| **React can't reach API** | Verify API is running on http://localhost:5000/health |
| **Port already in use** | Change port via environment: `$env:ASPNETCORE_URLS='http://localhost:5001'` |

## Daily Workflow

```bash
# Terminal 1: Start API
cd src/TrueCommerce.Api
dotnet run

# Terminal 2: Start React UI
cd src/TrueCommerce.Web
npm start

# Terminal 3: Run tests (optional)
cd tests/TrueCommerce.Api.Tests
dotnet test --watch
```

## Stopping Services

- **API**: Press `Ctrl+C` in the API terminal
- **React**: Press `Ctrl+C` in the React terminal
- **SQL Server**: Will continue running (normal)

## Performance Notes

- **Event Pipeline**: Processes end-to-end in < 5 seconds
- **Database**: Indexed for fast queries on PartnerID and Severity
- **LLM Classification**: ~2-3 seconds (with Azure OpenAI)
- **Memory**: Lightweight, < 500MB for both services

## CI/CD and GitHub Actions

Local deployment does NOT run GitHub Actions (that's for CI/CD validation). 

For testing without Docker:
```bash
dotnet build -c Release
dotnet test -c Release --collect:"XPlat Code Coverage"
```

See `.github/workflows/ci.yml` for full CI/CD pipeline configuration.

## Next Steps

1. ✅ Verify API responds to health checks
2. ✅ Verify database is accessible
3. ✅ Load React dashboard
4. ✅ Generate synthetic events
5. ✅ Review resolution traces
6. ✅ Analyze logs for errors

---

**Last Updated**: 2026-07-08  
**Status**: Local deployment fully verified  
**All systems operational without containerization**
