# Local Deployment Guide - TrueCommerce Agentic Anomaly Resolution

## Overview
TrueCommerce runs in Docker containers (API + UI) connected to your local SQL Server instance (SUBLIMENINJA\SQLEXPRESS).

## Deployment Architecture
```
┌─────────────────────────────────────────────────────┐
│  LOCAL MACHINE                                      │
├─────────────────────────────────────────────────────┤
│                                                     │
│  ┌─────────────────────────────────────────────┐  │
│  │  DOCKER CONTAINERS (Bridge Network)         │  │
│  │                                             │  │
│  │  ┌──────────────────┐  ┌───────────────┐  │  │
│  │  │  React UI        │  │  .NET 8.0 API │  │  │
│  │  │  :3000           │  │  :5000        │  │  │
│  │  └──────────────────┘  └───────────────┘  │  │
│  │                              │             │  │
│  │                              │ localhost:1433
│  └──────────────────────────────┼─────────────┘  │
│                                 │                │
│  ┌──────────────────────────────▼──────────────┐ │
│  │  SQL Server 2022 Express                    │ │
│  │  SUBLIMENINJA\SQLEXPRESS                    │ │
│  │  Database: TrueCommerce                     │ │
│  │  Port: 1433                                 │ │
│  └─────────────────────────────────────────────┘ │
│                                                     │
└─────────────────────────────────────────────────────┘
```

## Prerequisites

### 1. SQL Server Setup
- ✅ SQL Server 2022 Express running: `SUBLIMENINJA\SQLEXPRESS`
- ✅ TCP/IP enabled (for Docker access)
- ✅ Database and login created

Verify:
```powershell
Get-Service MSSQL$SQLEXPRESS | Select-Object Status
sqlcmd -S "SUBLIMENINJA\SQLEXPRESS" -E -Q "SELECT @@VERSION"
```

### 2. Docker
- Docker Desktop installed and running
- Sufficient disk space (>5GB recommended)

### 3. Connection Configuration
Automatically configured in `docker-compose.yml`:
```
Server: host.docker.internal\SQLEXPRESS
Database: TrueCommerce
Login: docker_app
Password: DockerApp@2024!Secure
```

## Quick Start

### Step 1: Start Docker Containers
```bash
cd c:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution

docker-compose up -d
```

**Wait for containers to initialize (~30 seconds):**
```bash
docker-compose ps

# Should see:
# NAME                STATUS
# truecommerce-api    Up (health: healthy)
# truecommerce-web    Up (health: healthy)
```

### Step 2: Access the System

**Dashboard:**
- URL: http://localhost:3000
- Open in browser and verify "API Status" shows healthy

**API:**
- Health: http://localhost:5000/health
- Swagger: http://localhost:5000/swagger
- Logs: http://localhost:5000/system/logs

### Step 3: Verify End-to-End

1. Click "Refresh" in dashboard → Generates synthetic event
2. Check "Anomalies" → Event classified by AI
3. Check "Logs" → Full pipeline execution visible
4. Check "Resolution" → Tool orchestration results

## Stopping Services

```bash
# Stop containers (data preserved)
docker-compose down

# Stop and remove volumes (clean slate)
docker-compose down -v

# View logs
docker-compose logs -f api
docker-compose logs -f web
```

## Troubleshooting

| Issue | Solution |
|-------|----------|
| `Cannot connect to localhost:3000` | Verify Docker Desktop is running: `docker ps` |
| `Cannot connect to localhost:5000` | Check API logs: `docker logs truecommerce-api` |
| `Connection timeout to SQLEXPRESS` | Verify SQL Server is running and accessible |
| `Login failed for docker_app` | Re-run SQL setup script with admin privileges |
| `Port 3000 already in use` | Stop other services or change port in docker-compose.yml |
| `Docker image build fails` | Ensure .NET 8.0 SDK is installed locally, rebuild: `docker-compose build --no-cache` |

### Check SQL Server Connection from Docker

```bash
# Test from API container
docker exec truecommerce-api dotnet TrueCommerce.Api.dll

# View database tables
docker exec truecommerce-api sqlcmd -S host.docker.internal\SQLEXPRESS -U docker_app -P "DockerApp@2024!Secure" -d TrueCommerce -Q "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES"
```

## Configuration

### Environment Variables (docker-compose.yml)

**API:**
```yaml
ConnectionStrings__DefaultConnection: Server=host.docker.internal\SQLEXPRESS;...
FoundryRuntimeOptions__Endpoint: https://AgenticEnvironment.services.ai.azure.com/openai/v1
FoundryRuntimeOptions__Deployment: gpt54mini
FoundryRuntimeOptions__FallbackMode: Deterministic
```

**UI:**
```yaml
REACT_APP_API_URL: http://api:5000
```

### Modify Configuration

1. Edit `docker-compose.yml`
2. Rebuild containers: `docker-compose build`
3. Restart: `docker-compose up -d`

## Performance

- **Startup time**: ~30 seconds (API + UI)
- **Database migration**: ~5 seconds (first run only)
- **Event pipeline**: < 5 seconds end-to-end
- **Memory usage**: ~1GB for both containers
- **Storage**: ~500MB Docker images + database

## Development Notes

### Rebuilding Images
```bash
# Rebuild after code changes
docker-compose build

# Rebuild without cache
docker-compose build --no-cache

# Rebuild and restart
docker-compose build && docker-compose up -d
```

### Volume Mounts
For live development (not recommended for production):
```yaml
volumes:
  - ./src/TrueCommerce.Api:/app/src
  - ./src/TrueCommerce.Web/src:/app/src
```

### Debugging
Enable verbose logging in appsettings:
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "Microsoft": "Information"
    }
  }
}
```

## Running Tests

Tests run in Docker context:
```bash
# Build test image
docker build -f Dockerfile.test -t truecommerce-tests .

# Run tests in container
docker run --rm truecommerce-tests dotnet test

# View coverage
docker run --rm -v $(pwd)/coverage:/app/coverage truecommerce-tests dotnet test /p:CollectCoverage=true
```

## Monitoring

### View Real-Time Logs
```bash
docker-compose logs -f api    # API logs
docker-compose logs -f web    # UI build/startup logs
```

### Check Health
```bash
curl http://localhost:5000/health      # API health
curl http://localhost:3000              # UI responsive
```

### Database Queries
Connect to `SUBLIMENINJA\SQLEXPRESS` from SQL Server Management Studio:
- Server: `SUBLIMENINJA\SQLEXPRESS`
- Database: `TrueCommerce`
- Login: `docker_app` / `DockerApp@2024!Secure`

## Resetting Data

### Clear All Data (Keeps Schema)
```sql
-- Connect to SQL Server directly
DELETE FROM ResolutionTraces WHERE 1=1;
DELETE FROM TriagedEvents WHERE 1=1;
DELETE FROM Anomalies WHERE 1=1;
DELETE FROM CanonicalEvents WHERE 1=1;
DELETE FROM RawEvents WHERE 1=1;
```

### Recreate Everything
```bash
# Stop and remove all data
docker-compose down -v

# Restart (migrations will recreate schema)
docker-compose up -d
```

## CI/CD and GitHub Actions

GitHub Actions pipeline runs in Linux environment (not on local machine):
- See `.github/workflows/ci.yml` for CI configuration
- Tests run on Ubuntu with .NET 8.0
- Security scanning enforces code quality

Local Docker deployment is for development only.

## Production Deployment

This guide covers local development only. For production:
1. Run SQL Server in separate managed environment
2. Deploy Docker images to container registry
3. Use orchestration platform (Kubernetes, Docker Swarm, Azure Container Instances)
4. Implement load balancing and auto-scaling
5. Enable authentication and RBAC
6. Configure monitoring and alerting

---

**Last Updated**: 2026-07-08  
**Status**: Local Docker deployment operational  
**System**: Ready for development and testing
