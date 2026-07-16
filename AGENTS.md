# TrueCommerce Development - Project Requirements

## 🎯 Primary Goal
Complete the TrueCommerce Agentic Anomaly Resolution platform per Technical Assessment requirements.
- **100% completion** of all Technical Assessment deliverables
- **95-100% test coverage** minimum
- **End-to-end functionality** fully tested and working
- **Local Docker deployment** with local SQL Server
- **NO production deployment** - mock in GitHub, deploy locally only

---

## 🏗️ Architecture Requirements

### Deployment Model
- **API (.NET 8.0)**: Docker container on port 5000
- **UI (React)**: Docker container on port 3000  
- **Database**: Local SQL Server (SUBLIMENINJA\SQLEXPRESS) - NOT in Docker
- **Authentication**: Windows Auth for local development
- **AI**: Azure Foundry (gpt54mini at AgenticEnvironment.services.ai.azure.com/openai/v1)

### System Type
- **Option 2**: Agentic Anomaly Resolution (NOT Option 1 - intelligent event monitoring)
- **Event-driven** autonomous pipeline
- **LLM-based classification** with deterministic fallback
- **Tool orchestration** with multi-iteration reasoning (up to 5 iterations)
- **8 event categories** with 1-5 severity scoring
- **Persistent audit trails** of all decisions

### Key Components
- Event classification (LLM)
- Tool orchestration (5 operational tools)
- Database persistence (SQL Server with retry logic)
- Synthetic event generation for testing
- GitHub Actions CI/CD with security scanning

---

## 📋 Workflow Discipline

### Before Starting Work
1. Create/reuse GitHub issue with full details
2. Move issue to **In Progress**
3. Create feature branch: `feature/issue-#XXX`
4. Work on ONE issue per branch

### During Implementation
- Write **comprehensive tests** (unit + integration + E2E)
- Run **code review** (multi-agent review)
- Check **UI for errors** (screenshot/test manually)
- Check **logs for errors** (look at API logs)
- **NO automatic commits** - explicit approval required
- Implement feature completely before moving to next

### After Implementation
- **Commit with detailed message** explaining what and why
- **Push to master** immediately
- **Close GitHub issue** with completion comment
- **Add new issue** if gaps discovered

---

## 📦 Deliverables Checklist

### Documentation
- [ ] Technical Assessment requirements verification
- [ ] System architecture documentation
- [ ] UI user guide (non-technical)
- [ ] API documentation (Swagger/OpenAPI)
- [ ] Deployment guide

### Code
- [ ] All API endpoints implemented (20+)
- [ ] Database models with indexes
- [ ] Service layer with business logic
- [ ] Repository pattern for data access
- [ ] Error handling and graceful degradation

### Testing
- [ ] Unit tests (85+ tests)
- [ ] Integration tests (50+ tests)
- [ ] End-to-end tests (17+ tests)
- [ ] Error scenario testing
- [ ] Performance validation (< 5s per pipeline)

### Observability
- [ ] Serilog structured logging
- [ ] Rolling daily log files (14-day retention)
- [ ] Real-time log streaming to UI
- [ ] Health check endpoints
- [ ] Performance metrics

### Deployment
- [ ] Docker Compose configuration
- [ ] GitHub Actions CI/CD pipeline
- [ ] Security scanning
- [ ] Local deployment guide
- [ ] Data seeding capability

---

## 🔧 Technical Stack

### Backend
- **.NET 8.0** with async/await
- **Entity Framework Core** for ORM
- **Serilog** for structured logging
- **Azure.AI.OpenAI** for LLM
- **SQL Server 2022 Express** for persistence
- **GitHub Actions** for CI/CD

### Frontend
- **React 18** with Vite
- **TypeScript** for type safety
- **Real-time log streaming** via EventSource/SSE
- **Dashboard with 8+ tabs** (Overview, Partners, Events, Anomalies, Resolution, Schema, Orchestration, Logs)

### Database
- **SQL Server 2022 Express**
- **Windows Authentication**
- **Entity migrations** (code-first)
- **Retry logic** with exponential backoff
- **Connection pooling**

---

## 📊 Logging Requirements

### Backend (Serilog)
- Rolling daily files: `logs/truecommerce-YYYYMMDD.log`
- Format: `{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Source}: {Message}`
- Retention: 14 days
- Sinks: Console (Docker stdout) + File + UI Stream
- Enrichment: Machine name, environment, context

### Frontend (UI)
- Real-time log streaming via SSE
- Display last 200 entries
- Color-coded by log level (Info/Warning/Error/Debug)
- Show: Timestamp, Level, Source, Message
- Auto-refresh on new entries

### Endpoints
- `GET /system/logs` - JSON snapshot
- `GET /system/logs/stream` - Server-Sent Events (text/event-stream)

---

## 🚨 Known Blockers

### Current Issue: SQL Server TCP/IP
**Status**: Blocking Triage/Resolution functionality
**Solution Required**:
1. Open SQL Server Configuration Manager
2. Navigate to: SQL Server Network Configuration → Protocols for SQLEXPRESS
3. **Enable TCP/IP** (port 1433)
4. **Restart SQL Server** service
5. Restart Docker: `docker-compose down && docker-compose up -d`

**Verification**:
```powershell
sqlcmd -S localhost,1433 -U docker_app -P "DockerApp@2024!Secure" -Q "SELECT 1"
```

---

## 📁 Project Structure

```
TrueCommerce.Solution/
├── src/
│   ├── TrueCommerce.Api/              # .NET 8.0 API
│   │   ├── Application/               # Services, agents, tools
│   │   ├── Infrastructure/            # Repositories, logging, resilience
│   │   ├── Controllers/               # REST endpoints
│   │   └── Program.cs                 # Serilog + DI setup
│   └── TrueCommerce.Web/              # React dashboard
│       └── src/App.tsx                # Main component
├── tests/
│   └── TrueCommerce.Api.Tests/        # 135+ tests
├── Assignment/                         # Technical Assessment docs
├── docker-compose.yml                 # Docker configuration
├── CLAUDE.md                          # This file
├── LOCAL_DEPLOYMENT.md                # Setup guide
├── USER_GUIDE.md                      # UI documentation
└── FINAL_COMPLETION.md                # Verification checklist
```

---

## 📌 Key Decisions

- **No Docker SQL Server**: Use local instance for faster iteration
- **Serilog + Streaming**: Proper logging with file persistence + UI visibility
- **Multi-iteration LLM**: Up to 5 reasoning loops per anomaly for better decisions
- **Event-driven**: Autonomous synthetic pipeline for testing
- **Code-first migrations**: EF Core with versioned schemas
- **Graceful degradation**: API continues even if database unavailable

---

## ✅ Quality Standards

- **Testing**: 95-100% coverage, all green
- **Code**: Clean, typed, well-commented (comments only for WHY, not WHAT)
- **Performance**: < 5 seconds per end-to-end pipeline execution
- **Security**: No secrets in code, GitHub Actions security scanning
- **Documentation**: Every deliverable documented for users and developers
- **Commits**: Clear messages, one feature per commit, pushed immediately

---

## ⚡ Development Principles

### Non-Negotiable Rules
1. **Don't stop** - Keep working until all requirements complete (implicit, no need to ask)
2. **Multi-agent development** - Use multiple agents to work features in parallel
3. **GitHub-first** - Create detailed issue BEFORE starting work
4. **One issue = One commit** - Each GitHub issue gets one feature branch
5. **Close on merge** - Issue closes when committed and tests pass
6. **No approval loops** - Just execute with discipline per AGENTS.md
7. **Remove noise** - Refine/clean code before committing (no debug code, unused vars, etc.)
8. **ROOT FOLDER DISCIPLINE** - Only essential files in root:
   - `docker-compose.yml` (deployment config)
   - `README.md` (project overview)
   - `.gitignore` (version control rules)
   - `AGENTS.md` (this rules file)
   - `Dockerfile` (container build)
   - `.github/workflows/*` (CI/CD pipelines)
   - **Assignment source docs (PRD/SD/prompt/delivery model) → `assignment/` subfolder**
   - **ALL other files → `implementation/` subfolder**
   - **NEVER create unnecessary documentation/scripts in root**

### The Loop
```
Create Issue (full details) 
  ↓
Spawn Multi-Agent Team
  ↓
Implement + Test + Review
  ↓
Commit (reference issue)
  ↓
Close Issue (move to Done)
  ↓
Next Issue
```

---

## 🔄 Workflow Commands

**Start work on issue**:
```bash
git checkout -b feature/issue-#XXX
# Work + test + review + commit
git push origin feature/issue-#XXX
# Close issue on GitHub
```

**Test locally**:
```bash
docker-compose up -d
curl http://localhost:5000/health
curl http://localhost:3000
```

**View logs**:
```bash
docker logs truecommerce-api
curl http://localhost:5000/system/logs
# Or: Dashboard → Logs tab
```

**Commit template**:
```
Brief title (50 chars max)

Detailed explanation of what changed and why.
- Bullet points for key changes
- Reference GitHub issue #XXX
- Note any breaking changes

Co-Authored-By: Claude Haiku 4.5 <noreply@anthropic.com>
```

---

## 📋 Procedural Workflows

### Procedure 1: Start New Feature Implementation

**When**: Ready to implement a new GitHub issue

**Steps**:
1. **Review Issue**
   - Read full issue description and acceptance criteria
   - Understand scope and dependencies
   - Identify affected code areas

2. **Create Branch**
   ```bash
   git checkout master
   git pull origin master
   git checkout -b feature/issue-#XXX
   ```

3. **Update GitHub Issue**
   - Move to "In Progress" status
   - Add comment: "Starting implementation"

4. **Plan Implementation**
   - Identify affected files/modules
   - Design data model changes (if any)
   - Plan API endpoints needed
   - List test scenarios

5. **Implement**
   - Write code in small commits
   - Test locally: `docker-compose up -d`
   - Run tests: `dotnet test`

6. **Test Thoroughly**
   - Unit tests passing
   - Integration tests passing
   - UI manually tested
   - Logs checked for errors

7. **Code Review**
   - Multi-agent review (ask Claude to review)
   - Fix any issues found
   - Verify test coverage

8. **Commit & Push**
   ```bash
   git add .
   git commit -m "Clear message explaining changes"
   git push origin feature/issue-#XXX
   ```

9. **Close Issue**
   - Merge PR if needed
   - Close GitHub issue with completion comment
   - Reference commit hash

---

### Procedure 2: Fix a Bug or Issue

**When**: Something is broken or not working

**Steps**:
1. **Identify Root Cause**
   - Check logs: `curl http://localhost:5000/system/logs`
   - Check UI errors: Open browser DevTools
   - Check Docker logs: `docker logs truecommerce-api`

2. **Create Bugfix Branch**
   ```bash
   git checkout -b bugfix/issue-#XXX
   ```

3. **Write Failing Test First**
   - Test that reproduces the bug
   - Verify it fails: `dotnet test`

4. **Fix the Bug**
   - Minimal changes to fix root cause
   - Don't refactor unrelated code

5. **Verify Fix**
   - Test now passes
   - No new test failures
   - Manual testing confirms fix

6. **Commit & Push**
   ```bash
   git commit -m "Fix: Brief description of bug and fix"
   git push origin bugfix/issue-#XXX
   ```

---

### Procedure 3: Daily Development Routine

**Every development session**:

1. **Start of Day**
   ```bash
   cd c:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution
   git checkout master
   git pull origin master
   docker-compose down && docker-compose up -d
   ```

2. **Check Status**
   ```bash
   curl http://localhost:5000/health
   curl http://localhost:3000
   # Verify no errors in docker logs
   docker logs truecommerce-api | tail -20
   ```

3. **Pick Next Issue**
   - Review GitHub project board
   - Select highest priority "To Do" item
   - Move to "In Progress"

4. **Create Branch & Work**
   - Follow "Procedure 1: Start New Feature"
   - Commit frequently (every 30-60 min)
   - Push after each feature is complete

5. **End of Day**
   - All work committed and pushed
   - All branches have PR or are ready to merge
   - GitHub issues updated with status
   - Tests passing

---

### Procedure 4: Run Locally (Development)

**When**: Developing features, testing, debugging

**IMPORTANT**: Run locally FIRST. Containerize Docker ONLY after app is working.

**Steps**:
1. **Verify Prerequisites**
   ```powershell
   # Check SQL Server is running
   sqlcmd -S "SUBLIMENINJA\SQLEXPRESS01" -E -Q "SELECT @@VERSION"
   
   # Check .NET SDK
   dotnet --version
   
   # Check Node.js
   node --version
   ```

2. **Terminal 1: Start API Locally**
   ```bash
   cd src/TrueCommerce.Api
   dotnet run
   # Listens on: http://localhost:5097 (check launchSettings.json)
   ```

3. **Terminal 2: Start React UI**
   ```bash
   cd src/TrueCommerce.Web
   npm install    # First time only
   npm run dev
   # Listens on: http://localhost:5173 (or as shown in terminal)
   ```

4. **Test Endpoints**
   ```bash
   # API Health
   curl http://localhost:5097/health
   
   # Swagger Documentation
   curl http://localhost:5097/swagger
   
   # Test Triage
   curl -X POST http://localhost:5097/events/triage \
     -H "Content-Type: application/json" \
     -d @triage-request.json
   ```

5. **Verify UI**
   - Open http://localhost:5173 (React)
   - Dashboard should load with 8 tabs
   - Try clicking buttons (may error until Resolution is implemented)

6. **Troubleshoot**
   - Check .NET logs: Look at terminal output
   - Check React build: `npm run build` to verify TypeScript
   - Database issues: `sqlcmd -S "SUBLIMENINJA\SQLEXPRESS01" -E -Q "SELECT * FROM Partners"`
   - Kill processes: `Get-Process dotnet | Stop-Process` or `lsof -i :5097` in WSL

---

### Procedure 4b: Deploy to Docker (After App Works)

**When**: Ready to containerize for production

**Steps**:
1. **Build Containers**
   ```bash
   docker-compose down -v     # Clean state (if exists)
   docker-compose up -d --build
   sleep 30
   ```

2. **Verify Health**
   ```bash
   curl http://localhost:5000/health
   curl http://localhost:3000
   ```

3. **Troubleshoot Docker Issues**
   ```bash
   # View container logs
   docker logs truecommerce-api
   docker logs truecommerce-web
   
   # Check network connectivity
   docker exec truecommerce-api curl http://api:5000/health
   
   # Restart containers
   docker-compose restart
   ```

4. **Note**: Docker deployment requires SQL Server network access
   - If using local SQL Server, ensure TCP/IP is enabled
   - May need to adjust connection string for `host.docker.internal`
   - VPN can block Docker ↔ host communication

---

### Procedure 5: Create and Link GitHub Issues

**When**: New work identified

**Steps**:
1. **Write Issue Details**
   - Title: Clear, specific (50 chars max)
   - Description: Problem statement
   - Acceptance Criteria: 3-5 bullet points
   - Labels: priority, area, type
   - Estimate: Points if using estimation

2. **Create via CLI**
   ```bash
   gh issue create \
     --title "Brief title" \
     --body "Description with acceptance criteria" \
     --label "priority: high" \
     --label "area: api"
   ```

3. **Link to Project**
   - Add to GitHub project board
   - Move to "To Do" column

4. **Reference in Code**
   - When implementing: mention in commit message
   - When closing: close automatically with "Fixes #XXX"

---

### Procedure 6: Run Tests & Check Coverage

**When**: Before committing code

**Steps**:
1. **Unit Tests**
   ```bash
   cd src/TrueCommerce.Api
   dotnet test --configuration Release
   # Verify: All tests pass
   ```

2. **Integration Tests**
   ```bash
   dotnet test --configuration Release --filter "Integration"
   # Verify: No failures
   ```

3. **Check Coverage**
   ```bash
   dotnet test \
     --configuration Release \
     /p:CollectCoverage=true \
     /p:CoverageFormat=opencover
   # Verify: 95-100% target met
   ```

4. **Specific Test**
   ```bash
   dotnet test --filter "TestClassName"
   ```

---

### Procedure 7: Code Review Checklist

**Before committing, verify**:

- [ ] Code compiles with 0 errors
- [ ] All tests pass (unit + integration + E2E)
- [ ] Test coverage 95-100%
- [ ] No console.log or debug code
- [ ] Comments only on WHY, not WHAT
- [ ] Database migrations included
- [ ] API endpoints documented
- [ ] UI tested manually
- [ ] No secrets in code (check `.env` files)
- [ ] Git commit message is clear
- [ ] GitHub issue referenced in commit

---

**Last Updated**: 2026-07-08  
**Status**: Core infrastructure complete, awaiting SQL Server TCP/IP enablement  
**Next Step**: Enable TCP/IP on local SQL Server, then test Triage/Resolution functionality
