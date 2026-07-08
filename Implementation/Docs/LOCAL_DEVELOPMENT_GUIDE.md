# Local Development Guide - Agentic Anomaly Resolution Platform

**Last Updated:** 2026-07-07  
**Status:** Production-Ready for Local Testing

---

## Quick Start (Docker)

### Prerequisites
- Docker Desktop installed and running
- Docker Compose v2.0+
- 4GB RAM available
- 5GB disk space

### Launch Full Stack

```bash
cd /path/to/TrueCommerce/Solution

# Build and start all services
docker-compose up --build

# Wait for SQL Server health check (~30 seconds)
# You'll see: "sqlserver is healthy"
```

### Access Services

| Service | URL | Purpose |
|---------|-----|---------|
| API | http://localhost:5000 | REST API endpoints |
| Swagger | http://localhost:5000/swagger | OpenAPI documentation |
| Dashboard | http://localhost:3000 | React UI |
| SQL Server | localhost:1433 | Database (sa/YourStrong@Password123) |

### Verify Everything Works

```bash
# In another terminal
curl http://localhost:5000/health
# Expected: {"Status":"Healthy","Service":"TrueCommerce.Api"}

curl http://localhost:3000
# Expected: React dashboard loads
```

### Stop Services

```bash
docker-compose down

# Preserve database
docker-compose down --volumes

# Remove everything
docker-compose down -v
```

---

## Local Development (Without Docker)

### Prerequisites
- .NET 10.0 SDK installed
- SQL Server 2019+ (local or remote)
- Node.js 20+ (for React UI)

### Database Setup

```bash
# Update connection string in appsettings.json
# Default: Server=localhost\SQLEXPRESS;Database=TrueCommerce;...

# Apply migrations
dotnet ef database update -p src/TrueCommerce.Api/

# Verify database created
# Check: SQL Server → TrueCommerce database exists
```

### Run API

```bash
cd src/TrueCommerce.Api

# Restore dependencies
dotnet restore

# Run in development mode
dotnet run

# Expected output:
# Now listening on: http://localhost:5000
# Application started. Press Ctrl+C to shut down.
```

### Run Dashboard UI

```bash
cd src/TrueCommerce.Web

# Install dependencies (first time only)
npm install

# Start development server
npm start

# Browser opens to http://localhost:3000
```

### Run Tests

```bash
cd /path/to/TrueCommerce/Solution

# Run all tests
dotnet test tests/TrueCommerce.Api.Tests/

# Run specific test class
dotnet test --filter "TriageServiceTests"

# Run with detailed output
dotnet test --logger "console;verbosity=detailed"

# Generate coverage report
dotnet test /p:CollectCoverage=true /p:CoverageFormat=opencover
```

---

## Testing the Platform

### 1. Health Check
```bash
GET http://localhost:5000/health
```

**Expected Response:**
```json
{
  "Status": "Healthy",
  "Service": "TrueCommerce.Api"
}
```

### 2. View Operational Catalog
```bash
GET http://localhost:5000/operational/partners
GET http://localhost:5000/operational/anomalies
```

### 3. Triage an Event
```bash
POST http://localhost:5000/events/triage

{
  "PartnerId": "00000000-0000-0000-0000-000000000001",
  "CorrelationId": "TEST-001",
  "SourceSystem": "EDI",
  "SourceFormat": "X12",
  "ObservedAtUtc": "2026-07-07T12:00:00Z",
  "Events": [
    {
      "EventType": "997Missing",
      "ExternalReference": "PO-12345",
      "RawPayload": "Missing acknowledgement"
    }
  ]
}
```

**Expected Response:**
```json
{
  "PartnerId": "00000000-0000-0000-0000-000000000001",
  "CorrelationId": "TEST-001",
  "Classification": "MissingAcknowledgement",
  "Severity": 4,
  "AiStatus": "Succeeded",
  "Confidence": 0.93,
  "Remediation": "Check partner health"
}
```

### 4. Resolve an Anomaly
```bash
POST http://localhost:5000/anomalies/resolve

{
  "AnomalyId": "00000000-0000-0000-0000-000000000010",
  "PartnerId": "00000000-0000-0000-0000-000000000001",
  "TriageResult": {
    "Classification": "MissingAcknowledgement",
    "Severity": 4
  },
  "BusinessContext": {
    "PartnerTier": "Tier1",
    "DocumentType": "X12",
    "ExpectedCadence": "Daily"
  }
}
```

### 5. Start Synthetic Event Generation
```bash
POST http://localhost:5000/api/broadcaster/start

# Response:
{
  "message": "Broadcaster started",
  "running": true
}
```

### 6. Monitor Synthetic Events
```bash
# Get current status
GET http://localhost:5000/api/broadcaster/status

# Response:
{
  "running": true,
  "eventCount": 42
}

# Set event interval (2 seconds)
POST http://localhost:5000/api/broadcaster/interval?intervalMs=2000

# Stop broadcaster
POST http://localhost:5000/api/broadcaster/stop
```

### 7. View System Logs
```bash
GET http://localhost:5000/system/logs

# Stream logs in real-time
GET http://localhost:5000/system/logs/stream
```

---

## Dashboard UI Features

### Overview Section
- Service health status
- Active anomaly count
- Recent event summary
- System metrics

### Partners Section
- Catalog table (Name, Tier, Cadence)
- Last successful sync times
- Active status indicator

### Events Section
- Recent events grid
- Filter by partner
- View raw payload
- Correlation tracking

### Anomalies Section
- Anomaly list with status
- Partner context
- Resolution trace links

### Resolution Section
- Triage & trace display
- Tool invocation status
- Escalation flags
- Confidence scores

### Logs Section
- Live log streaming
- Filter by level (Info, Warning, Error)
- Timestamp display
- Search capability

---

## Troubleshooting

### Docker Issues

**Problem:** "Docker daemon not running"
```
Solution: Start Docker Desktop
```

**Problem:** "Port 5000 already in use"
```bash
# Change port in docker-compose.yml
api:
  ports:
    - "5001:5000"  # Change 5000 to unused port
```

**Problem:** "SQL Server fails to start"
```bash
# Increase Docker memory limit
# Docker Desktop → Preferences → Resources → Memory (set to 4GB+)

docker-compose logs sqlserver
```

**Problem:** "Cannot connect to database"
```bash
# Wait for SQL Server to be healthy
docker-compose logs sqlserver
# Look for: "SQL Server is now ready for client connections"

# Test connection manually
docker exec truecommerce-sqlserver /opt/mssql-tools/bin/sqlcmd \
  -S localhost -U sa -P YourStrong@Password123 -Q "SELECT 1"
```

### API Issues

**Problem:** "Failed to connect to database"
```
Check appsettings.json connection string
Make sure SQL Server is running
Run: dotnet ef database update
```

**Problem:** "Health check endpoint returns error"
```bash
# Verify API is running
curl http://localhost:5000/health -v

# Check logs
dotnet run --verbose
```

**Problem:** "Provider tests fail"
```
Ensure FoundryMode is set to "Deterministic"
Check appsettings.Development.json
Run: dotnet test --logger "console;verbosity=detailed"
```

### UI Issues

**Problem:** "Dashboard doesn't load"
```bash
# Check API is running at port 5000
curl http://localhost:5000/health

# Check React dev server
npm start logs
# Should show: "Compiled successfully"

# Clear browser cache
# Ctrl+Shift+Delete (Windows/Linux)
# Cmd+Shift+Delete (Mac)
```

**Problem:** "API calls return 404"
```
Make sure endpoint URLs in .env match running API port
Dashboard expects: REACT_APP_API_URL=http://localhost:5000
```

---

## Database Schema

### Core Tables

**Partners**
- Id (GUID)
- PartnerCode (string)
- PartnerName (string)
- PartnerTier (Tier1/Tier2/Tier3)
- IsActive (boolean)
- ExpectedCadence (Daily/Hourly)

**RawEvents**
- Id (GUID)
- PartnerId (FK)
- SourceSystem (EDI/API/ERP)
- SourceFormat (X12/JSON/XML)
- ObservedAtUtc (datetime)
- RawPayload (nvarchar(max))

**CanonicalEvents**
- Id (GUID)
- PartnerId (FK)
- EventType (string)
- NormalizedSummary (string)
- ProcessedAtUtc (datetime)

**Anomalies**
- Id (GUID)
- PartnerId (FK)
- DetectedAtUtc (datetime)
- Status (Active/Resolved)

**ResolutionTraces**
- Id (GUID)
- AnomalyId (FK)
- FinalStatus (Resolved/Escalated/Deferred/Blocked)
- Reasoning (nvarchar(max))
- EscalationFlag (boolean)

**ToolCallRecords**
- Id (GUID)
- TraceId (FK)
- ToolName (string)
- Status (Succeeded/Failed)
- Response (nvarchar(max))

---

## Configuration Files

### appsettings.json
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost\\SQLEXPRESS;Database=TrueCommerce;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "FoundryRuntimeOptions": {
    "FallbackMode": "Deterministic",
    "Endpoint": "https://your-foundry-instance.api.ai",
    "DeploymentName": "agentic-anomaly",
    "ApiVersion": "2024-08-01-preview"
  }
}
```

### .env (React UI)
```
REACT_APP_API_URL=http://localhost:5000
REACT_APP_LOG_LEVEL=INFO
REACT_APP_REFRESH_INTERVAL=5000
```

---

## Performance Tips

### API Performance
- Indexing: Queries on PartnerId and CorrelationId are indexed
- Caching: SystemLogStream keeps last 200 entries in memory
- Connection pooling: Default pool size 100
- Async: All database operations use async/await

### Database Performance
- Run `DBCC DBREINDEX` for index maintenance
- Monitor query plans in SQL Server Management Studio
- Set `MAX_POOL_SIZE=100` for connection pooling

### UI Performance
- Dashboard re-renders every 5 seconds (configurable)
- React.memo used for expensive components
- Virtual scrolling for large event lists

---

## Monitoring & Debugging

### View Live Logs
```bash
# In browser console
fetch('http://localhost:5000/system/logs/stream')
  .then(r => r.body.getReader())
  .then(reader => {
    while(true) {
      const {done, value} = await reader.read()
      if(done) break
      console.log(new TextDecoder().decode(value))
    }
  })
```

### Database Queries
```sql
-- Active connections
SELECT * FROM sys.dm_exec_sessions WHERE session_id > 50

-- Recent anomalies
SELECT TOP 10 * FROM ResolutionTraces ORDER BY CreatedAtUtc DESC

-- Tool execution history
SELECT * FROM ToolCallRecords WHERE CreatedAtUtc > DATEADD(HOUR, -1, GETUTCDATE())

-- Event processing rate
SELECT COUNT(*) FROM CanonicalEvents WHERE ProcessedAtUtc > DATEADD(HOUR, -1, GETUTCDATE())
```

### Performance Profiling
```bash
# .NET Core profiling
dotnet trace collect -p [PID] -o trace.nettrace
dotnet trace report trace.nettrace

# Memory usage
dotnet counters monitor System.Runtime -p [PID]
```

---

## CI/CD Pipeline Validation

The GitHub Actions workflow runs automatically on:
- Push to `feature/*` branches
- Pull requests to `master`

**Pipeline Stages:**
1. Build — Compiles all projects
2. Test — Runs 55 unit/integration tests
3. Security Scan — Checks for vulnerabilities
4. Code Quality — Enforces TreatWarningsAsErrors=true
5. Publish — Creates artifacts

**View Results:**
- GitHub Actions tab → Select workflow run
- Check specific job logs
- Download coverage reports

---

## Next Steps

1. **Local Testing**
   - [ ] Start Docker Compose
   - [ ] Access dashboard at http://localhost:3000
   - [ ] Send test events via Swagger
   - [ ] Monitor synthetic event generation

2. **Integration Testing**
   - [ ] Run full test suite: `dotnet test`
   - [ ] Generate coverage report
   - [ ] Verify CI/CD pipeline

3. **Database Validation**
   - [ ] Connect with SQL Server Management Studio
   - [ ] Verify schema and seed data
   - [ ] Check index performance

4. **Production Deployment**
   - [ ] Update connection strings
   - [ ] Configure Azure AI Foundry credentials
   - [ ] Set up backup strategy
   - [ ] Configure monitoring/alerts

---

## Support & Documentation

- **API Documentation**: http://localhost:5000/swagger
- **Code Documentation**: See `Implementation/*.md` files
- **Test Coverage**: Run `dotnet test /p:CollectCoverage=true`
- **Architecture**: See `SPEC_COVERAGE_VALIDATION.md`

---

## Version Information

- **.NET:** 10.0 LTS
- **Database:** SQL Server 2022
- **React:** 18.x
- **Docker:** 20.10+
- **Docker Compose:** 2.0+

---

Generated: 2026-07-07  
Last Tested: 2026-07-07  
Status: Production Ready ✅
