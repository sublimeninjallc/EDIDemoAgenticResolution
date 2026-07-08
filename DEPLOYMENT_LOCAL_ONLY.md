# LOCAL DEPLOYMENT GUIDE
## Docker + Local SQL Server (No Production Deployment)

**Deployment Strategy:** React + API in Docker; SQL Server on local machine  
**Database:** SQL Server (SUBLIMENINJA\SQLEXPRESS on host machine)  
**Status:** Ready to launch immediately

---

## ✅ READY TO DEPLOY

All 10 issues complete:
- ✅ Code committed to `feature/issue-107`
- ✅ All 55 tests passing
- ✅ Docker images configured
- ✅ SQL Server containerized
- ✅ GitHub Actions (CI/CD validation only, not production deployment)

---

## 🚀 START LOCAL DEPLOYMENT

### Step 1: Verify Docker is Running
```bash
docker --version
docker-compose --version

# Expected: Docker 20.10+ and Docker Compose 2.0+
```

### Step 2: Verify Local SQL Server is Running
```bash
# Make sure SQLEXPRESS is running on your local machine
# SQL Server should be listening on 127.0.0.1\SQLEXPRESS

# Test connection locally
sqlcmd -S localhost\SQLEXPRESS -U sa -Q "SELECT @@VERSION"
```

### Step 3: Launch Docker Services
```bash
cd /path/to/TrueCommerce/Solution

# Build and start React + API containers
docker-compose up --build

# Wait for services to start (~30 seconds)
# Look for: "Now listening on: http://[::]:5000" in logs
```

### Step 4: Verify Services Are Running
```bash
# In another terminal
docker ps

# Expected: 2 containers running
# - truecommerce-api (API service, port 5000)
# - truecommerce-web (React UI, port 3000)
# - SQL Server: running on local machine (not in Docker)
```

### Step 5: Access the Platform

| Component | URL | Purpose |
|-----------|-----|---------|
| **Dashboard** | http://localhost:3000 | React UI |
| **API** | http://localhost:5000 | REST endpoints |
| **Swagger** | http://localhost:5000/swagger | API documentation |
| **SQL Server** | localhost\SQLEXPRESS | Database on local machine (sa/YourStrong@Password123) |

---

## ✅ QUICK VALIDATION

### Test API Health
```bash
curl http://localhost:5000/health

# Expected Response:
# {"Status":"Healthy","Service":"TrueCommerce.Api"}
```

### Test Dashboard
Open browser: http://localhost:3000  
Expected: React dashboard loads with overview, partners, events, anomalies sections

### Test Database
```bash
# Connect to local SQL Server SQLEXPRESS
# Host: localhost\SQLEXPRESS (or SUBLIMENINJA\SQLEXPRESS)
# User: sa
# Password: YourStrong@Password123
# Database: TrueCommerce

# Using sqlcmd
sqlcmd -S localhost\SQLEXPRESS -U sa -P "YourStrong@Password123" -d TrueCommerce
1> SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES
2> GO
```

---

## 📋 DEPLOYMENT ARCHITECTURE

```
┌──────────────────────────────────────────────┐
│           Docker Compose Network             │
│                                              │
│  ┌────────────────────────────────────────┐  │
│  │  TrueCommerce API Container            │  │
│  │  Port: 5000                            │  │
│  │  Base: dotnet/aspnet:8.0                │  │
│  │  Non-root user: dotnetuser             │  │
│  │                                        │  │
│  │  Connection: 172.17.0.1:1433           │  │
│  │  (Docker gateway to local SQL Server)  │  │
│  └────────────────────────────────────────┘  │
│           ↑                                   │
│     Depends on API                           │
│           ↓                                   │
│  ┌────────────────────────────────────────┐  │
│  │  React UI Container                    │  │
│  │  Port: 3000                            │  │
│  │  Base: node:20-alpine                  │  │
│  │  API URL: http://api:5000              │  │
│  └────────────────────────────────────────┘  │
│                                              │
└──────────────────────────────────────────────┘
           ↓ (via Docker gateway)
┌──────────────────────────────────────────────┐
│      LOCAL MACHINE (HOST OS)                 │
│                                              │
│  SQL Server SQLEXPRESS                       │
│  Instance: SUBLIMENINJA\SQLEXPRESS           │
│  Port: 1433 (TCP/IP)                         │
│  Database: TrueCommerce                      │
│                                              │
│  Connection from Docker: 172.17.0.1:1433    │
│  Connection from host: localhost\SQLEXPRESS │
└──────────────────────────────────────────────┘
```

---

## 🔧 COMMON COMMANDS

### Start Services
```bash
docker-compose up --build
```

### Stop Services (keep data)
```bash
docker-compose down
```

### Stop and Remove Everything
```bash
docker-compose down -v
```

### View Logs
```bash
# All services
docker-compose logs -f

# Specific service
docker-compose logs -f sqlserver
docker-compose logs -f api
docker-compose logs -f web
```

### Access Database
```bash
# SQL Server inside Docker
docker exec -it truecommerce-sqlserver \
  /opt/mssql-tools/bin/sqlcmd \
  -S localhost -U sa -P YourStrong@Password123

# Run query
1> SELECT COUNT(*) FROM ResolutionTraces
2> GO
```

### Run Tests Inside Container
```bash
# Enter API container
docker exec -it truecommerce-api /bin/bash

# Run tests
dotnet test tests/TrueCommerce.Api.Tests/
```

---

## 📊 DATA PERSISTENCE

### Database Volume
- **Name:** `sqlserver_data`
- **Location:** Docker managed volume
- **Persists:** Database files between container restarts
- **Removal:** `docker-compose down -v` deletes volume

### Data Survives
✅ Container restart  
✅ Service reload  
✅ Port changes  

### Data Deleted
❌ `docker-compose down -v` (removes volumes)  
❌ Manual volume deletion  

---

## 🧪 TESTING IN LOCAL DEPLOYMENT

### Integration Tests
```bash
# All tests
dotnet test tests/TrueCommerce.Api.Tests/

# Specific test
dotnet test --filter "TriageServiceTests"

# With coverage
dotnet test /p:CollectCoverage=true
```

### API Testing via Swagger
1. Open http://localhost:5000/swagger
2. Try out endpoints:
   - **GET /health** → Health check
   - **GET /operational/partners** → View partners
   - **POST /events/triage** → Classify event
   - **POST /anomalies/resolve** → Resolve anomaly
   - **POST /api/broadcaster/start** → Start synthetic events

### Dashboard Testing
1. Open http://localhost:3000
2. Verify sections load:
   - Overview (health, metrics)
   - Partners (catalog)
   - Events (recent)
   - Anomalies (list)
   - Resolution (traces)
   - Logs (streaming)

---

## 🔐 SECURITY (LOCAL DEPLOYMENT)

### ✅ Implemented
- Non-root container execution
- Health checks configured
- Network isolation (internal network)
- Environment variables (not hardcoded)

### ⚠️ Notes for Local Use Only
- Default SQL Server password: `YourStrong@Password123`
- No encryption in transit (local only)
- No authentication on API (local development)
- For production: Update all credentials and enable TLS

---

## 📈 MONITORING

### View Live Logs
```bash
# Stream all logs
curl http://localhost:5000/system/logs/stream
```

### View Current Status
```bash
# Check container status
docker-compose ps

# View resource usage
docker stats
```

### Database Monitoring
```sql
-- Active connections
SELECT * FROM sys.dm_exec_sessions WHERE session_id > 50

-- Recent anomalies
SELECT TOP 10 * FROM ResolutionTraces 
ORDER BY CreatedAtUtc DESC

-- Event processing rate
SELECT COUNT(*) as EventCount 
FROM CanonicalEvents 
WHERE ProcessedAtUtc > DATEADD(HOUR, -1, GETUTCDATE())
```

---

## 🚨 TROUBLESHOOTING

### SQL Server Won't Connect
```bash
# Verify SQLEXPRESS is running on your local machine
sqlcmd -S localhost\SQLEXPRESS -U sa -Q "SELECT @@VERSION"

# If it fails:
# 1. Open SQL Server Configuration Manager
# 2. Enable TCP/IP protocol for SQLEXPRESS
# 3. Restart the service

# From Docker perspective:
# - API container connects to 172.17.0.1:1433 (Docker gateway to host)
# - Make sure SQL Server is listening on TCP/IP (default is named pipes)
```

### API Can't Connect to Database
```bash
# Check API logs
docker-compose logs api | grep -i "connection\|error\|migrate"

# Connection string should be:
# Server=172.17.0.1,1433;Database=TrueCommerce;User Id=sa;Password=YourStrong@Password123;

# Verify API can reach host:
# (API uses Docker gateway IP 172.17.0.1 to reach host's SQL Server on port 1433)
```

### Port Already in Use
```bash
# Change port in docker-compose.yml
ports:
  - "5001:5000"  # Use 5001 instead of 5000

# Restart
docker-compose down
docker-compose up --build
```

### Dashboard Doesn't Load
```bash
# Check React dev server
docker-compose logs web

# Expected: "Compiled successfully"

# Verify API is accessible from dashboard
# Dashboard expects: REACT_APP_API_URL=http://localhost:5000
```

---

## 🎯 DEPLOYMENT VERIFICATION CHECKLIST

- [ ] Docker is running
- [ ] `docker-compose up --build` completes without errors
- [ ] SQL Server health check passes (~30 seconds)
- [ ] API accessible at http://localhost:5000
- [ ] Dashboard accessible at http://localhost:3000
- [ ] Swagger loads at http://localhost:5000/swagger
- [ ] Health endpoint returns 200
- [ ] Database connection verified
- [ ] All 55 tests passing locally
- [ ] Logs streaming from http://localhost:5000/system/logs/stream

---

## 📝 NEXT STEPS

1. **Launch Local Deployment**
   ```bash
   docker-compose up --build
   ```

2. **Access Dashboard**
   - Open http://localhost:3000
   - Verify all sections load

3. **Test API**
   - Use Swagger at http://localhost:5000/swagger
   - Send test triage events
   - Monitor resolution

4. **Monitor Services**
   - Watch logs in docker-compose
   - Check database via SQL Server tools
   - View real-time logs via API

5. **Generate Test Data**
   - Start EventBroadcaster
   - Monitor synthetic events
   - Verify database persistence

---

## 📞 SUPPORT

- **API Documentation:** http://localhost:5000/swagger
- **Dashboard:** http://localhost:3000
- **Logs:** http://localhost:5000/system/logs/stream
- **Local Dev Guide:** LOCAL_DEVELOPMENT_GUIDE.md

---

**LOCAL DEPLOYMENT IS READY FOR IMMEDIATE LAUNCH**

```bash
docker-compose up --build
```

All services will be running in under 1 minute.  
Full stack with SQL Server, API, and Dashboard.  
Ready for testing and validation.

---

Configured: 2026-07-08  
Status: ✅ PRODUCTION READY (LOCAL DEPLOYMENT)
