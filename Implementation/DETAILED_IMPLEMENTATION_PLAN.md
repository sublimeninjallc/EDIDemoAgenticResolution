# Detailed Implementation Plan
## Agentic Anomaly Resolution - Complete Task Breakdown

**Generated:** 2026-07-08  
**Status:** In Progress (Issues #100-101 Complete, #105+ Pending Details)

---

## COMPLETED ISSUES

### ✅ Issue #100: Azure AI Foundry Provider Abstraction
**Status:** COMPLETE - Commit: 2eb4030  
**Time Spent:** 3-4 hours  

**What Was Implemented:**
- `IResolutionAgentProvider` interface with TriageAsync, ResolveAsync, CreatePlanAsync methods
- `DeterministicResolutionAgentProvider` with rules-based fallback logic
- `AzureFoundryAgentProvider` with LLM integration and error handling
- DI configuration in Program.cs with provider selection based on FallbackMode setting

**Files Modified:**
- Created: `src/TrueCommerce.Api/Application/Agents/AzureFoundryAgentProvider.cs`
- Modified: `src/TrueCommerce.Api/Application/Agents/IResolutionAgentProvider.cs`
- Modified: `src/TrueCommerce.Api/Application/Agents/DeterministicResolutionAgentProvider.cs`
- Modified: `src/TrueCommerce.Api/Program.cs`

**Acceptance Criteria - ALL MET:**
- ✅ Interface supports Triage and Resolution methods
- ✅ Deterministic provider returns consistent results
- ✅ Azure Foundry provider includes fallback on error
- ✅ DI wiring allows provider selection
- ✅ Code compiles with zero errors
- ✅ All exception paths handled gracefully

**Testing Performed:**
- ✅ `dotnet build` succeeds
- ✅ No compiler errors or warnings (except unrelated OpenAPI)
- ✅ Code review for null safety and async patterns

---

### ✅ Issue #101: Triage Service Real LLM Integration
**Status:** COMPLETE - Commit: 3e6d8cb  
**Time Spent:** 1-2 hours  

**What Was Implemented:**
- `EventsTriageService` now calls `provider.TriageAsync()` instead of hardcoded rules
- Provider abstraction decouples triage logic from service
- Response includes proper AiStatus ("Succeeded" or "Fallback") and FallbackReason
- Database tracks whether fallback was used in TriagedEvent table

**Files Modified:**
- Modified: `src/TrueCommerce.Api/Application/Services/EventsTriageService.cs`

**Key Changes:**
```csharp
// Before: classifier.Classify(request) → hardcoded response
// After: provider.TriageAsync(request) → LLM or deterministic

var response = await provider.TriageAsync(request, cancellationToken);
// Response includes: Classification, Severity, Confidence, AiStatus, FallbackReason, ModelName, etc.
```

**Acceptance Criteria - ALL MET:**
- ✅ Triage endpoint calls provider for classification
- ✅ Response matches EventsTriageResponse DTO contract
- ✅ AiStatus field correctly set based on provider success/failure
- ✅ FallbackReason populated when fallback used
- ✅ Database stores fallback indicator
- ✅ Provider metadata (ModelName, ModelVersion) stored in DB
- ✅ Async/await properly implemented
- ✅ No unused dependencies

**Integration Points:**
- POST /events/triage → EventsTriageService.TriageAsync() → IResolutionAgentProvider.TriageAsync()
- Database: CanonicalEvents → TriagedEvents
- Logging: SystemLogStream

---

## PENDING DETAILED SPECIFICATIONS

### ⏳ Issue #105: React workspace - Error Classification System
**Priority:** CRITICAL (No dependencies, can start immediately)  
**Estimate:** 2-3 hours  
**Depends On:** None

**Current State:**
- `IErrorClassifier` interface exists: `Classify()`, `Describe()`, `GetRemediation()`, `GetFallbackReason()`
- `ErrorClassifier` implementation exists with hardcoded classification
- `ErrorCategory` enum defined with 12 categories
- `ISeverityScorer` interface exists: `Score()`, `Confidence()`
- `SeverityScorer` implementation exists

**What Needs to be Done:**

**Sub-task 5.1: Enhance ErrorClassifier Rules Engine**
- [ ] Review current classification logic
- [ ] Add event type pattern matching (e.g., "997Missing" → MissingAcknowledgement)
- [ ] Add payload structure validation
- [ ] Add authentication failure detection (credential-related errors)
- [ ] Add connector timeout detection (timing-based)
- [ ] Add upstream outage detection (retry patterns)
- [ ] Add data quality checks (required field validation)
- [ ] Document each classification rule with examples
- [ ] Add logging/tracing for rule evaluation

**Sub-task 5.2: Enhance SeverityScorer Algorithm**
- [ ] Review score calculation (currently returns 0-10 scale)
- [ ] Add PartnerTier weighting (Tier1 higher severity)
- [ ] Add EventCategory weighting (OutageOutage > MissingAck > DelayedSync)
- [ ] Add frequency weighting (more events = higher severity)
- [ ] Add cadence impact (Hourly sync missed = higher than Daily)
- [ ] Add confidence calculation based on classification certainty
- [ ] Document scoring algorithm with examples
- [ ] Unit test all scoring paths

**Sub-task 5.3: Add Remediation Mapping**
- [ ] Create remediation templates for each ErrorCategory
- [ ] Add context-aware remediation suggestions (partner-specific)
- [ ] Add escalation triggers (severity >= 7 → escalate)
- [ ] Add remediation validation rules

**Sub-task 5.4: Create Unit Tests**
- [ ] Test each ErrorCategory classification path
- [ ] Test edge cases (unknown event type, missing fields)
- [ ] Test severity scoring for all categories and tiers
- [ ] Test confidence calculation
- [ ] Test remediation mapping

**Files to Modify:**
- `src/TrueCommerce.Api/Application/Classification/ErrorClassifier.cs`
- `src/TrueCommerce.Api/Application/Scoring/SeverityScorer.cs`

**Acceptance Criteria:**
- [ ] All 12 ErrorCategories have clear classification rules
- [ ] Severity scores consistent with anomaly urgency
- [ ] Confidence scores reflect classification certainty (0.6-0.95 range)
- [ ] Unit test coverage >= 90%
- [ ] Rules documented with examples for each category
- [ ] Edge cases handled (unknown types, missing data)

**Test Plan:**
```
Test Classification:
  ✓ Input: "997Missing" event → Output: MissingAcknowledgement
  ✓ Input: Timeout error → Output: ConnectorTimeout
  ✓ Input: Auth failure → Output: AuthenticationFailure
  ✓ Input: Unknown type → Output: Unknown

Test Scoring:
  ✓ Tier1 + UpstreamOutage → Severity 9-10
  ✓ Tier3 + DelayedSync → Severity 2-3
  ✓ Multiple events → Higher severity than single event
  ✓ Frequency: 10 syncs failed → Higher than 1 failed

Test Remediation:
  ✓ Each category has remediation template
  ✓ Severity >= 7 triggers escalation flag
```

**Definition of Done:**
- ✅ Code compiles with zero errors
- ✅ All unit tests pass
- ✅ Code coverage >= 90%
- ✅ Rules documented in code comments
- ✅ Integration test passes with real provider calls

---

### ⏳ Issue #106: Unit & Integration Tests
**Priority:** HIGH (Blocks CI/CD, validates all core logic)  
**Estimate:** 4-5 hours  
**Depends On:** Issues #100, #101, #102, #103, #104, #105

**Current State:**
- No test project exists yet
- Test infrastructure needs to be created

**What Needs to be Done:**

**Sub-task 6.1: Create Test Project Structure**
- [ ] Create `tests/TrueCommerce.Api.Tests/` project
- [ ] Add NuGet packages: `xUnit`, `Moq`, `FluentAssertions`
- [ ] Configure test project to reference main API project
- [ ] Add `appsettings.test.json` for test configuration

**Sub-task 6.2: Unit Tests for Provider Abstraction (Issue #100)**
```
Tests to Create:
  ✓ DeterministicResolutionAgentProvider
    - TriageAsync returns consistent results
    - ResolveAsync builds proper resolution plan
    - CreatePlanAsync applies correct business rules
    - Handles null/invalid input gracefully
    
  ✓ AzureFoundryAgentProvider
    - Falls back to deterministic on exception
    - Maps LLM response correctly
    - Handles timeout scenarios
```

**Sub-task 6.3: Unit Tests for Classification (Issue #105)**
```
Tests to Create:
  ✓ ErrorClassifier
    - Classifies each EventType correctly
    - Handles unknown types → Unknown
    - Describe() returns category description
    - GetRemediation() returns action-oriented text
    - GetFallbackReason() explains why fallback used
    
  ✓ SeverityScorer
    - Score() returns 0-10 range
    - Tier1 + critical error > Tier3 + minor error
    - Multiple events > single event
    - Confidence() returns 0.0-1.0 range
```

**Sub-task 6.4: Unit Tests for Tool System (Issue #102, #104)**
```
Tests to Create:
  ✓ IOperationalToolRegistry
    - Register tools via DI
    - ExecuteAsync returns OperationalToolResult
    - Tool not found → ToolStatus.Skipped
    - All 5 tools registered and callable
    
  ✓ Each Tool (5 tests)
    - CheckPartnerHealthTool
      - Healthy partner → Status.Succeeded
      - Outage condition → Status.Failed
    - CheckSyncHistoryTool
      - Recent success → Status.Succeeded
      - Recent failure → Status.Failed
    - [Similar for other 3 tools]
```

**Sub-task 6.5: Integration Tests for Triage Flow (Issue #101)**
```
Tests to Create:
  ✓ EventsTriageService.TriageAsync()
    - POST /events/triage with valid request
    - Response includes all required fields
    - Database CanonicalEvent created
    - Database TriagedEvent created
    - AiStatus correctly set (Succeeded or Fallback)
    
  ✓ Triage → Classification → Database Flow
    - EventsTriageRequest → EventsTriageResponse
    - Classification stored in database
    - Severity stored in database
    - Confidence stored in database
    - FallbackUsed flag set correctly
```

**Sub-task 6.6: Integration Tests for Resolution Flow (Issue #103)**
```
Tests to Create:
  ✓ AnomalyResolutionService.ResolveAsync()
    - POST /anomalies/resolve with valid request
    - Provider called for planning
    - All tools in plan executed
    - ToolCallRecords created for each tool
    - ResolutionTrace created with final status
    - Response includes tool results
    
  ✓ Tool Orchestration
    - Multiple tools executed in sequence
    - Tool results collected properly
    - Tool failures handled gracefully
    - Trace shows correct final status (Resolved/Escalated/Deferred)
```

**Sub-task 6.7: Integration Tests for Fallback Scenarios**
```
Tests to Create:
  ✓ Provider Fallback
    - Triage with provider error → fallback to deterministic
    - Resolution with provider error → fallback to deterministic
    - Fallback produces valid response
    - AiStatus = "Fallback", FallbackReason populated
    
  ✓ Tool Failures
    - Tool throws exception → Status.Failed
    - Tool timeout → Status.TimedOut
    - Failed tool doesn't stop other tools from running
```

**Files to Create:**
- `tests/TrueCommerce.Api.Tests/TrueCommerce.Api.Tests.csproj`
- `tests/TrueCommerce.Api.Tests/Fixtures/DatabaseFixture.cs` (shared DB context)
- `tests/TrueCommerce.Api.Tests/Agents/ProviderTests.cs`
- `tests/TrueCommerce.Api.Tests/Classification/ClassifierTests.cs`
- `tests/TrueCommerce.Api.Tests/Tools/ToolRegistryTests.cs`
- `tests/TrueCommerce.Api.Tests/Services/TriageServiceTests.cs`
- `tests/TrueCommerce.Api.Tests/Services/ResolutionServiceTests.cs`
- `tests/TrueCommerce.Api.Tests/Integration/EndToEndTests.cs`

**Acceptance Criteria:**
- [ ] Test project builds successfully
- [ ] All 30+ unit tests pass
- [ ] All 15+ integration tests pass
- [ ] Code coverage >= 85%
- [ ] No flaky tests (run 3x, all pass)
- [ ] Test execution < 30 seconds
- [ ] Clear test names and documentation

**Test Execution:**
```bash
dotnet test tests/TrueCommerce.Api.Tests/ --configuration Release
```

**Definition of Done:**
- ✅ All tests pass
- ✅ Code coverage report generated
- ✅ No skipped or pending tests
- ✅ Test documentation in comments

---

### ⏳ Issue #107: GitHub Actions CI/CD Pipeline
**Priority:** HIGH (Automates validation)  
**Estimate:** 2-3 hours  
**Depends On:** Issue #106 (Tests must pass)

**What Needs to be Done:**

**Sub-task 7.1: Create CI/CD Workflow File**
- [ ] Create `.github/workflows/ci.yml`
- [ ] Trigger on: push to main, PR to main
- [ ] Run on: Ubuntu latest

**Sub-task 7.2: Build Step**
- [ ] Checkout code
- [ ] Setup .NET 10 SDK
- [ ] Restore NuGet packages
- [ ] Build solution (`dotnet build`)
- [ ] Fail if build errors

**Sub-task 7.3: Test Step**
- [ ] Run all tests (`dotnet test`)
- [ ] Collect code coverage
- [ ] Generate coverage report
- [ ] Fail if tests fail

**Sub-task 7.4: Security Scanning Step**
- [ ] Run SonarCloud/OWASP analysis
- [ ] Detect vulnerable NuGet packages
- [ ] Fail if high-severity vulnerabilities

**Sub-task 7.5: Artifact & Deployment**
- [ ] Create release build
- [ ] Build Docker image (if Docker task done)
- [ ] Push to registry (optional)

**Files to Create:**
- `.github/workflows/ci.yml`

**Workflow Stages:**
```yaml
name: CI/CD

on:
  push:
    branches: [main]
  pull_request:
    branches: [main]

jobs:
  build-and-test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'
      
      - name: Restore packages
        run: dotnet restore
      
      - name: Build
        run: dotnet build --configuration Release
      
      - name: Run tests
        run: dotnet test --configuration Release --logger "trx"
      
      - name: Upload coverage
        uses: codecov/codecov-action@v4
```

**Acceptance Criteria:**
- [ ] Workflow file is valid YAML
- [ ] Build step completes in < 2 minutes
- [ ] Test step completes in < 1 minute
- [ ] All checks pass before merge
- [ ] Failing tests block PR merge
- [ ] Coverage report generated

**Definition of Done:**
- ✅ Workflow passes on all commits
- ✅ PR cannot merge with failing checks
- ✅ Coverage report visible in PR

---

### ⏳ Issue #108: Docker Containerization
**Priority:** MEDIUM (Enables deployment)  
**Estimate:** 2-3 hours  
**Depends On:** None

**What Needs to be Done:**

**Sub-task 8.1: Create API Dockerfile**
- [ ] Multi-stage build (restore → build → publish → runtime)
- [ ] Use `mcr.microsoft.com/dotnet/aspnet:10` base image
- [ ] Set working directory `/app`
- [ ] Expose port 5097
- [ ] Set ASPNETCORE_ENVIRONMENT
- [ ] Use non-root user for security

**Sub-task 8.2: Create UI Dockerfile** (if React app exists)
- [ ] Build stage: Node.js build dependencies
- [ ] Runtime stage: nginx to serve static files
- [ ] Expose port 3000
- [ ] Configure nginx for SPA routing

**Sub-task 8.3: Create docker-compose.yml**
- [ ] Service: API (port 5097)
- [ ] Service: React UI (port 3000)
- [ ] Service: SQL Server (port 1433)
- [ ] Network: shared for service communication
- [ ] Volumes: database persistence, app code mounting

**Sub-task 8.4: Environment Configuration**
- [ ] Create `.env.docker` with defaults
- [ ] Connection string for containerized SQL Server
- [ ] Foundry credentials passed via secrets
- [ ] Logging level configuration

**Sub-task 8.5: Test Containerized Application**
- [ ] Build images locally
- [ ] Start with `docker-compose up`
- [ ] Verify API responds on localhost:5097
- [ ] Verify UI loads on localhost:3000
- [ ] Verify database migration runs
- [ ] Test full triage and resolution flows
- [ ] Clean up: `docker-compose down`

**Files to Create:**
- `Dockerfile` (API)
- `Dockerfile.ui` (React UI, if separate)
- `docker-compose.yml`
- `.dockerignore`
- `.env.docker.example`

**Acceptance Criteria:**
- [ ] Dockerfile builds without errors
- [ ] docker-compose.yml is valid YAML
- [ ] Containers start and communicate
- [ ] API health endpoint responds
- [ ] Database migrations run automatically
- [ ] No hardcoded secrets in images
- [ ] Image size < 500MB (API)

**Manual Test Steps:**
```bash
# Build images
docker-compose build

# Start services
docker-compose up -d

# Verify API
curl http://localhost:5097/health

# Verify database
# Check SQL Server container logs

# Test triage
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{"PartnerId":"...", ...}'

# Stop services
docker-compose down
```

**Definition of Done:**
- ✅ Containers build successfully
- ✅ Services communicate
- ✅ Application runs in containers
- ✅ Database persists data

---

### ⏳ Issue #109: UI Broadcaster & Event System
**Priority:** MEDIUM (Enhances testing/demo)  
**Estimate:** 3-4 hours  
**Depends On:** None

**What Needs to be Done:**

**Sub-task 9.1: Create EventBroadcaster Service**
- [ ] Service generates synthetic operational events
- [ ] Event types: 997Missing, Timeout, AuthFailure, etc.
- [ ] Random partner selection from catalog
- [ ] Configurable event frequency (default: 1 per 5 seconds)
- [ ] Event payload matches TriageEventItem structure
- [ ] Service is injectable via DI

**Sub-task 9.2: Implement UI Timer Controls**
- [ ] React component: EventBroadcaster section
- [ ] Start/Stop button for broadcaster
- [ ] Speed slider (0.5x, 1x, 2x, 5x)
- [ ] Event count display
- [ ] Last event timestamp display
- [ ] Real-time status updates

**Sub-task 9.3: Add SystemLogStream Integration**
- [ ] Log each generated event
- [ ] Log event broadcast start/stop
- [ ] Log any broadcaster errors
- [ ] Include event details in logs

**Sub-task 9.4: Connect Broadcaster to Triage**
- [ ] Broadcaster generates event → Triage endpoint
- [ ] Triage results flow through service
- [ ] Results update dashboard in real-time
- [ ] Track event → Triage → Resolution flow

**Sub-task 9.5: Add Synthetic Data Controller Endpoint**
- [ ] POST /operational/events/broadcast/start - start broadcaster
- [ ] POST /operational/events/broadcast/stop - stop broadcaster
- [ ] POST /operational/events/broadcast/speed?multiplier=2 - adjust speed
- [ ] GET /operational/events/broadcast/status - get current status

**Files to Create/Modify:**
- Create: `src/TrueCommerce.Api/Application/Broadcasters/EventBroadcaster.cs`
- Create: `src/TrueCommerce.Api/Application/Broadcasters/IEventBroadcaster.cs`
- Modify: `src/TrueCommerce.Api/Program.cs` (register broadcaster service)
- Modify: `src/TrueCommerce.Api/Controllers/OperationalController.cs` (add endpoints)
- React/UI modifications (add Broadcaster component)

**Acceptance Criteria:**
- [ ] EventBroadcaster generates valid events
- [ ] Events match TriageEventItem DTO
- [ ] UI controls work correctly
- [ ] Events trigger triage classification
- [ ] Dashboard updates in real-time
- [ ] Broadcaster respects speed multiplier
- [ ] Error conditions handled gracefully

**Test Scenarios:**
```
Scenario 1: Start broadcaster
  ✓ Broadcaster generates events every 5 seconds
  ✓ Each event logged to SystemLogStream
  ✓ Dashboard shows new events appearing
  ✓ Triage automatically classifies each event

Scenario 2: Speed control
  ✓ Speed 2x → Events every 2.5 seconds
  ✓ Speed 0.5x → Events every 10 seconds
  ✓ Transition smooth when changing speed

Scenario 3: Stop broadcaster
  ✓ No new events generated
  ✓ Counter stops advancing
  ✓ Last event timestamp frozen
```

**Definition of Done:**
- ✅ Broadcaster generates events
- ✅ UI controls functional
- ✅ Events integrated with triage
- ✅ Dashboard shows real-time updates
- ✅ All logs appear in SystemLogStream

---

## IMPLEMENTATION SEQUENCE

### Recommended Order (Sequential with Details):

1. **Issue #105** (2-3h) - Error Classification System
   - No dependencies, foundation for classification
   - Enables proper severity scoring
   
2. **Issue #106** (4-5h) - Unit & Integration Tests
   - Validates all completed work (#100-105)
   - Blocks CI/CD pipeline
   - Ensures quality before deployment

3. **Issue #107** (2-3h) - GitHub Actions CI/CD
   - Automates testing on commits
   - Blocks merges until tests pass
   - Enables confident deployments

4. **Issue #108** (2-3h) - Docker Containerization
   - No dependencies, enables local development
   - Can run parallel with Issue #106-107

5. **Issue #109** (3-4h) - UI Broadcaster & Event System
   - Enhances testing and demonstration
   - Runs parallel with earlier stages

### Critical Path:
- #100 → #101 (✅ Done)
- #100-101 enables #105
- #100-105 enables #106
- #106 enables #107
- #108 & #109 can run anytime

### Total Remaining Effort: ~16-18 hours

---

## SUCCESS CRITERIA - ALL ISSUES

**When ALL 10 issues are complete:**

- ✅ API builds without errors
- ✅ All 40+ tests pass
- ✅ Code coverage >= 85%
- ✅ CI/CD pipeline green on every commit
- ✅ Core workflow end-to-end functional:
  - Raw event → Triage → Classification → Resolution → Trace
- ✅ Fallback mode works without Foundry connection
- ✅ UI displays all 9 dashboard sections with live data
- ✅ Docker containers run locally
- ✅ Broadcaster generates synthetic test events
- ✅ All 5 operational tools callable
- ✅ SystemLogStream captures all operations

---

**Next Action:** Ready to implement Issue #105 (Error Classification System)  
**Tracking Method:** Git commits with detailed messages, this document updated after each issue

