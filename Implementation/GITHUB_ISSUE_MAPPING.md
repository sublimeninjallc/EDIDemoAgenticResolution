# GitHub Issue to Task Mapping
## Agentic Anomaly Resolution - Speckit Tasks → GitHub Issues

**Status:** Ready for Pending state assignment  
**Total Issues:** 10  
**Phase Mapping:** Phase 1 (Critical) → Phase 2 (Testing) → Phase 3 (Deploy)  

---

## 1-to-1 Task Mapping

| GitHub Issue | Speckit Task | Title | Phase | Priority | Hours |
|--------------|--------------|-------|-------|----------|-------|
| #1 | CORE-PROVIDER | Azure AI Foundry Provider Abstraction | 1 | CRITICAL | 3-4 |
| #2 | CORE-TRIAGE | Triage Service Real LLM Integration | 1 | CRITICAL | 4-5 |
| #3 | SHARED-CONTRACTS | Tool Registry & Interface | 1 | CRITICAL | 2-3 |
| #4 | CORE-API | Resolution + Tool Calling | 1 | CRITICAL | 5-6 |
| #5 | AGENT-TOOLS | Five Operational Tools | 1 | CRITICAL | 4-5 |
| #6 | REACT-WORKSPACE | Error Classification System | 1 | CRITICAL | 2-3 |
| #7 | TESTS | Unit & Integration Tests | 2 | HIGH | 4-5 |
| #8 | CI-CD | GitHub Actions CI/CD Pipeline | 2 | HIGH | 2-3 |
| #9 | DOCKER | Docker Containerization | 3 | MEDIUM | 2-3 |
| #10 | BROADCASTER | UI Broadcaster & Event System | 3 | MEDIUM | 3-4 |

---

## Dependency Chain

```
Phase 1 Critical Path:
├─ #1 (Provider) [START HERE - no deps]
│  ├─→ #2 (Triage LLM) [depends: #1]
│  ├─→ #3 (Tool Registry) [depends: #1]
│  │  └─→ #5 (Tools) [depends: #3]
│  │     └─→ #4 (Resolution) [depends: #1, #3, #5]
│  └─→ #6 (Classification) [no deps from #1, parallel]

Phase 2:
└─ #7 (Tests) [depends: #1-6]
   └─→ #8 (CI/CD) [depends: #7]

Phase 3 (Parallel):
├─ #9 (Docker) [no deps]
└─ #10 (Broadcaster) [no deps]
```

---

## Issue Details

### Issue #1: Azure AI Foundry Provider Abstraction
- **Speckit Task:** CORE-PROVIDER
- **Phase:** 1 (CRITICAL UNBLOCKER)
- **Blocks:** #2, #3, #4
- **Effort:** 3-4 hours
- **Status:** 🟡 PENDING
- **Description:** Create IResolutionAgentProvider interface with Deterministic and AzureFoundry implementations

### Issue #2: Triage Service Real LLM Integration
- **Speckit Task:** CORE-TRIAGE
- **Phase:** 1 (CRITICAL)
- **Depends On:** #1
- **Effort:** 4-5 hours
- **Status:** 🟡 PENDING
- **Description:** Wire real LLM calls into OperationalCatalog.Triage() with fallback

### Issue #3: Tool Registry & Interface
- **Speckit Task:** SHARED-CONTRACTS
- **Phase:** 1 (CRITICAL)
- **Depends On:** #1
- **Blocks:** #4, #5
- **Effort:** 2-3 hours
- **Status:** 🟡 PENDING
- **Description:** Create IOperationalTool interface and ToolRegistry implementation

### Issue #4: Resolution Service Real LLM + Tool Calling
- **Speckit Task:** CORE-API
- **Phase:** 1 (CRITICAL)
- **Depends On:** #1, #3, #5
- **Effort:** 5-6 hours
- **Status:** 🟡 PENDING
- **Description:** Implement resolution endpoint with LLM + tool orchestration

### Issue #5: Five Operational Tools Implementation
- **Speckit Task:** AGENT-TOOLS
- **Phase:** 1 (CRITICAL)
- **Depends On:** #3
- **Effort:** 4-5 hours
- **Status:** 🟡 PENDING
- **Description:** Implement 5 mock tools (health, sync history, outreach, ticket, escalation)

### Issue #6: Error Classification System
- **Speckit Task:** REACT-WORKSPACE
- **Phase:** 1 (CRITICAL)
- **Depends On:** None
- **Effort:** 2-3 hours
- **Status:** 🟡 PENDING
- **Description:** Create ErrorCategory enum and classification rules engine

### Issue #7: Unit & Integration Tests
- **Speckit Task:** TESTS
- **Phase:** 2 (TESTING)
- **Depends On:** #1-6
- **Effort:** 4-5 hours
- **Status:** 🟡 PENDING
- **Description:** Comprehensive test suite for all core services

### Issue #8: GitHub Actions CI/CD Pipeline
- **Speckit Task:** CI-CD
- **Phase:** 2 (VALIDATION)
- **Depends On:** #7
- **Effort:** 2-3 hours
- **Status:** 🟡 PENDING
- **Description:** Create GitHub Actions workflow for build/test/security

### Issue #9: Docker Containerization
- **Speckit Task:** DOCKER
- **Phase:** 3 (DEPLOYMENT)
- **Depends On:** None (can run parallel)
- **Effort:** 2-3 hours
- **Status:** 🟡 PENDING
- **Description:** Dockerfile + docker-compose for local development

### Issue #10: UI Broadcaster & Event System
- **Speckit Task:** BROADCASTER
- **Phase:** 3 (DEPLOYMENT)
- **Depends On:** None (can run parallel)
- **Effort:** 3-4 hours
- **Status:** 🟡 PENDING
- **Description:** Synthetic event broadcaster and timer controls

---

## Execution Roadmap

### Day 1: Foundation
1. Start #1 (Foundry Provider) - 3-4 hours
2. Start #3 (Tool Registry) - 2-3 hours  
3. Start #6 (Classification) - 2-3 hours
**Day 1 Parallel:** All three can run in parallel

### Day 2: Core Features
1. Start #2 (Triage LLM) - depends on #1 ✓
2. Start #5 (Tools) - depends on #3 ✓
3. Continue #4 (Resolution) - depends on #1, #3, #5 ✓
**Day 2:** After #1, #3, #5 complete, #4 can proceed

### Day 3: Testing
1. Start #7 (Tests) - depends on #1-6 ✓
**Day 3:** After Phase 1 complete

### Day 4: CI/CD & Deployment
1. Start #8 (CI/CD) - depends on #7 ✓
2. Start #9 (Docker) - no deps, can start anytime
3. Start #10 (Broadcaster) - no deps, can start anytime

---

## Summary

- **Total Issues:** 10
- **Total Estimated Effort:** 32-41 hours
- **Critical Path:** #1 → #3/#6 → #2/#5 → #4 → #7 → #8
- **Parallel Tracks:** Phases 2 & 3 can run alongside Phase 1
- **No Code Changes:** ✅ Confirmed (planning only)
- **Gap Analysis:** ✅ 3 passes completed with 0 blockers

**Ready for:** Move all 10 issues to "Pending" state on GitHub Project board

