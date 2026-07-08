# Tasks to GitHub Issues Mapping
## Agentic Anomaly Resolution - Spec-Driven Implementation

**Generated:** 2026-07-07  
**Baseline Tag:** baseline-2026-07-07  
**Status:** Planning phase - NO CODE CHANGES YET  

---

## Mapping Strategy

This document maps speckit-generated tasks to GitHub issues. Each task gets:
- A GitHub issue (create or reuse existing)
- Clear acceptance criteria
- Validation steps
- Status tracking (Pending → In Progress → Review → Done)

**Current State:** 10 GitHub issues to be created/updated from this breakdown

---

## PHASE 1: CRITICAL UNBLOCKERS (Highest Priority)

### Issue 1: Azure AI Foundry Provider Abstraction
**Priority:** CRITICAL  
**Complexity:** Medium  
**Estimate:** 3-4 hours  

**Description:**
Create the agent provider abstraction layer so triage and resolution can call either mock providers or real Foundry.

**Tasks:**
- [ ] Create `IResolutionAgentProvider` interface
- [ ] Implement `DeterministicAgentProvider` (fallback/mock)
- [ ] Implement `AzureFoundryAgentProvider` (runtime)
- [ ] Add provider factory
- [ ] Wire credentials from local.secrets.json
- [ ] Add configuration for provider selection

**Acceptance Criteria:**
- Interface defined and documented
- Mock provider returns deterministic responses
- Foundry provider can connect to AgenticEnvironment project
- Configuration can switch providers via env var
- Tests pass for both providers

**Validation:**
- Mock provider returns same output on repeated calls
- Foundry provider connects without errors
- OperationalCatalog.Triage/Resolve use provider pattern

**Blocks:** Issues 2, 3, 4 (cannot test without this)

---

### Issue 2: Triage Service Real LLM Integration
**Priority:** CRITICAL  
**Complexity:** High  
**Estimate:** 4-5 hours  
**Depends On:** Issue 1

**Description:**
Update `OperationalCatalog.Triage()` to call real LLM (via provider) instead of hardcoded classification.

**Tasks:**
- [ ] Replace hardcoded classification with provider call
- [ ] Build triage prompt from event context
- [ ] Parse LLM response into EventsTriageResponse
- [ ] Validate response against schema
- [ ] Implement fallback on LLM failure
- [ ] Add confidence scoring
- [ ] Log all triage attempts

**Acceptance Criteria:**
- Triage endpoint calls LLM when available
- Response matches EventsTriageResponse contract
- Fallback to rules-based classification on failure
- AiStatus field correctly set ("Succeeded" or "Fallback")
- FallbackReason populated when fallback used

**Validation:**
- Run triage endpoint, verify LLM was called
- Disable Foundry, verify fallback works
- Response validates against schema

**Blocks:** Issue 5 (resolution depends on working triage)

---

### Issue 3: Resolution Service Real LLM + Tool Calling
**Priority:** CRITICAL  
**Complexity:** Very High  
**Estimate:** 5-6 hours  
**Depends On:** Issue 1

**Description:**
Update `OperationalCatalog.Resolve()` to call real LLM with tool definitions and handle tool results.

**Tasks:**
- [ ] Build resolution prompt with triage context + tool definitions
- [ ] Call LLM with tool definitions
- [ ] Parse LLM tool-call requests
- [ ] Invoke tools from registry
- [ ] Collect tool results
- [ ] Return updated trace to LLM for next iteration
- [ ] Build final resolution trace with all steps
- [ ] Implement escalation logic
- [ ] Add confidence calculation

**Acceptance Criteria:**
- Resolution endpoint calls LLM
- Tools are defined and passed to LLM
- Tool results are captured and logged
- FinalStatus reflects agent decision
- EscalationFlag set correctly
- Trace includes all tool invocations

**Validation:**
- Run resolution endpoint, verify tool names in output
- Verify trace contains tool results
- Escalation flag set for tier-1 + low confidence

**Blocks:** Issue 6 (tools depend on this)

---

### Issue 4: Tool Registry & Interface
**Priority:** CRITICAL  
**Complexity:** Medium  
**Estimate:** 2-3 hours  
**Depends On:** Issue 1

**Description:**
Create tool interfaces and registry so agent can invoke tools programmatically.

**Tasks:**
- [ ] Define `IOperationalTool` interface
- [ ] Create tool request/response DTOs
- [ ] Build `ToolRegistry` class
- [ ] Implement tool registration
- [ ] Implement tool invocation mechanism
- [ ] Add tool result collection
- [ ] Create tool definitions for LLM

**Acceptance Criteria:**
- Interface supports tool registration
- Registry can be queried by tool name
- Tools can be invoked with parameters
- Results are captured in trace
- Tool definitions serializable to JSON for LLM

**Validation:**
- Registry can register 5 tools
- All tools can be invoked
- Results properly collected

**Blocks:** Issue 5, 6 (tools not callable without this)

---

### Issue 5: Five Operational Tools Implementation
**Priority:** CRITICAL  
**Complexity:** High  
**Estimate:** 4-5 hours  
**Depends On:** Issue 4

**Description:**
Implement 5 mock operational tools that agent can call.

**Tasks:**
- [ ] `CheckPartnerHealth` tool
- [ ] `CheckSyncHistory` tool  
- [ ] `SendPartnerOutreach` tool
- [ ] `OpenInternalTicket` tool
- [ ] `EscalateToHuman` tool
- [ ] Add tool response mocking
- [ ] Add tool error handling

**Acceptance Criteria:**
- All 5 tools implement IOperationalTool
- Each tool accepts expected parameters
- Each tool returns structured response
- Tools can handle failures gracefully
- Tool names match what agent expects

**Validation:**
- Each tool callable from tool registry
- Tool responses parse correctly
- Error handling works

**Blocks:** Issue 3, 6 (agent can't call tools without these)

---

### Issue 6: Error Classification System
**Priority:** CRITICAL  
**Complexity:** Medium  
**Estimate:** 2-3 hours  

**Description:**
Build extensible error classification and remediation system.

**Tasks:**
- [ ] Define `ErrorCategory` enum (5-10 categories)
- [ ] Create `ErrorClassifier` service
- [ ] Implement classification rules
- [ ] Build remediation suggestion mapping
- [ ] Add severity scoring algorithm
- [ ] Implement fallback classifier
- [ ] Add category-based policy rules

**Acceptance Criteria:**
- Enum defines valid categories
- Classifier categorizes events correctly
- Severity scored 0-10
- Remediation suggestions consistent per category
- Fallback works without LLM

**Validation:**
- Triage returns valid categories
- Severity scores make sense
- Fallback doesn't crash

**Blocks:** None directly, but improves issue 2

---

## PHASE 2: TESTING & VALIDATION (High Priority)

### Issue 7: Unit & Integration Tests
**Priority:** HIGH  
**Complexity:** High  
**Estimate:** 4-5 hours  
**Depends On:** Issues 1-6

**Description:**
Create comprehensive test project with unit and integration tests.

**Tasks:**
- [ ] Create `TrueCommerce.Tests` project
- [ ] Unit tests for error classification
- [ ] Unit tests for severity scoring
- [ ] Integration tests for `/events/triage` endpoint
- [ ] Integration tests for `/anomalies/resolve` endpoint
- [ ] Mock LLM provider tests
- [ ] Tool registry tests
- [ ] Fallback behavior tests
- [ ] High-severity escalation tests

**Acceptance Criteria:**
- Test project builds
- All core services have unit tests
- Both endpoints have integration tests
- Mock provider tests pass
- Fallback path tested
- Escalation logic tested

**Validation:**
- Run `dotnet test`
- 80%+ code coverage on critical paths
- All tests pass

**Blocks:** Issue 8 (CI won't work without tests)

---

### Issue 8: GitHub Actions CI/CD Pipeline
**Priority:** HIGH  
**Complexity:** Medium  
**Estimate:** 2-3 hours  
**Depends On:** Issue 7

**Description:**
Create GitHub Actions workflow for build, test, security checks.

**Tasks:**
- [ ] Create `.github/workflows/ci.yml`
- [ ] Add restore job
- [ ] Add build job
- [ ] Add test job
- [ ] Add security scan job (optional)
- [ ] Configure branch protection
- [ ] Document deployment strategy

**Acceptance Criteria:**
- Workflow triggers on push
- Build succeeds on main
- All tests run
- Security checks run
- Workflow is documented

**Validation:**
- Push to repo
- Workflow runs
- All checks pass

---

## PHASE 3: CONTAINERIZATION & DEPLOYMENT

### Issue 9: Docker Containerization
**Priority:** MEDIUM  
**Complexity:** Medium  
**Estimate:** 2-3 hours  

**Description:**
Create Dockerfile and docker-compose for local development and deployment.

**Tasks:**
- [ ] Create API Dockerfile
- [ ] Create UI Dockerfile
- [ ] Create docker-compose.yml
- [ ] Add SQL Server container
- [ ] Add health checks
- [ ] Add environment configuration
- [ ] Document local startup

**Acceptance Criteria:**
- API builds in container
- UI builds in container
- docker-compose up works
- Services communicate
- Health checks pass

**Validation:**
- Run `docker-compose up`
- Access dashboard on localhost:3000
- API responds on localhost:5097

---

### Issue 10: UI Broadcaster & Event System
**Priority:** MEDIUM  
**Complexity:** High  
**Estimate:** 3-4 hours  

**Description:**
Build synthetic event broadcaster and timer control for walkthrough demonstration.

**Tasks:**
- [ ] Create `BroadcasterService` background service
- [ ] Implement event generation logic
- [ ] Add database-backed configuration
- [ ] Create start/stop API endpoints
- [ ] Build UI controls for broadcaster
- [ ] Implement timer mechanism
- [ ] Add event replay logic

**Acceptance Criteria:**
- Broadcaster generates events on interval
- Start/stop controls work
- UI shows broadcaster status
- Interval configurable via database
- Events flow through triage→resolution

**Validation:**
- Start broadcaster
- Events appear in dashboard
- Can stop and restart
- Events trigger anomalies

---

## PHASE 4: DOCUMENTATION & POLISH

### Additional Tasks (Not as separate issues, included in related ones)

**In-App Documentation:**
- Help drawer with workflow guide
- Glossary of terms
- Endpoint summary
- Walkthrough instructions

**README Updates:**
- Local setup instructions
- How to run API and UI
- How to reset data
- Walkthrough flow
- CI/CD explanation

**Logging & Observability:**
- Configure Serilog
- Structured logging setup
- Correlation ID tracking
- Log redaction rules

---

## Task Summary

| Phase | Issue | Title | Priority | Hours | Status |
|-------|-------|-------|----------|-------|--------|
| 1 | #1 | Foundry Provider Abstraction | CRITICAL | 3-4 | 🟡 Pending |
| 1 | #2 | Triage Real LLM Integration | CRITICAL | 4-5 | 🟡 Pending |
| 1 | #3 | Resolution + Tool Calling | CRITICAL | 5-6 | 🟡 Pending |
| 1 | #4 | Tool Registry & Interface | CRITICAL | 2-3 | 🟡 Pending |
| 1 | #5 | Five Tools Implementation | CRITICAL | 4-5 | 🟡 Pending |
| 1 | #6 | Error Classification System | CRITICAL | 2-3 | 🟡 Pending |
| 2 | #7 | Unit & Integration Tests | HIGH | 4-5 | 🟡 Pending |
| 2 | #8 | GitHub Actions CI/CD | HIGH | 2-3 | 🟡 Pending |
| 3 | #9 | Docker Containerization | MEDIUM | 2-3 | 🟡 Pending |
| 3 | #10 | UI Broadcaster & Events | MEDIUM | 3-4 | 🟡 Pending |

**Total Estimated Effort:** 32-41 hours  
**Critical Path:** Issues 1, 4 → (2,3,5,6 in parallel) → 7 → 8

---

## Dependency Graph

```
Issue 1 (Foundry Provider)
    ├─→ Issue 2 (Triage LLM)
    ├─→ Issue 3 (Resolution + Tools)
    └─→ Issue 4 (Tool Registry)
            ├─→ Issue 5 (Five Tools)
            └─→ Issue 3 (Resolution)

Issue 7 (Tests) depends on Issues 1-6
Issue 8 (CI/CD) depends on Issue 7
Issues 9-10 (Deployment) are independent
```

---

## Gap Analysis Checklist

Run this checklist 3 times to ensure coverage:

### First Gap Analysis Pass: Foundry Integration ✓
- [ ] Foundry credentials available in local.secrets.json
- [ ] Foundry SDK selected
- [ ] Provider interface design solid
- [ ] Triage/Resolution can switch providers
- [ ] Error handling documented

### Second Gap Analysis Pass: Tool System ✓
- [ ] Tool interface supports all 5 tools
- [ ] Tool results can be passed to LLM
- [ ] Tool invocation error handling
- [ ] Tool registry is extensible
- [ ] Tool definitions serializable for LLM

### Third Gap Analysis Pass: End-to-End ✓
- [ ] Events flow: Raw → Triage → Resolution → Trace
- [ ] Anomalies populated from triage results
- [ ] Resolution trace includes all tool calls
- [ ] Fallback works end-to-end without LLM
- [ ] UI displays results correctly
- [ ] Logs capture all operations

---

## Next Steps

1. ✅ **Mapping document created** (this file)
2. ⏳ **Run Gap Analysis Pass 1** (Foundry integration)
3. ⏳ **Run Gap Analysis Pass 2** (Tool system)
4. ⏳ **Run Gap Analysis Pass 3** (End-to-end)
5. ⏳ **Create 10 GitHub issues** from this mapping
6. ⏳ **Move all issues to Pending**
7. ⏳ **Assign issues to specialists** (when implementation starts)

---

**Status:** Ready for Gap Analysis Phase 1  
**No Code Changes Made:** ✅ Confirmed  
**No GitHub Issues Created Yet:** ✅ Confirmed  
**All Tasks Documented:** ✅ Confirmed

