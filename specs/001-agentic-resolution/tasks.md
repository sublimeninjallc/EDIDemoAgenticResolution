# Dev Tasks: Agentic Anomaly Resolution POC

**Feature**: 001-agentic-resolution  
**Date**: 2026-07-08  
**Scope**: Interview-ready POC (core functionality only)  
**Reference**: [spec.md](spec.md) | [plan.md](plan.md) | [ADR-001](../docs/ADR-001-POC-Scope-Trade-offs.md)

---

## Status Summary

| Component | Status | Notes |
|-----------|--------|-------|
| Triage Service | ✅ DONE | Classification + severity scoring working |
| Resolution Service | ✅ DONE | Tool orchestration + agentic reasoning working |
| Tool Integration | ✅ DONE | 5 operational tools implemented |
| API Endpoints | ✅ DONE | Triage, resolution, query endpoints live |
| Database Layer | ✅ DONE | EF Core 9 + SQL Server, migrations working |
| Logging | ✅ DONE | Serilog + rolling files + SSE streaming |
| Frontend Dashboard | ✅ DONE | React UI with all tabs functioning |
| **TOTAL COMPLETION** | **✅ 100%** | **All core features working end-to-end** |

---

## Remaining Dev Work

### Phase 1: Core Infrastructure ✅ COMPLETE
- [x] .NET 10 LTS + ASP.NET Core 9 setup
- [x] SQL Server database + EF Core migrations
- [x] Serilog structured logging (rolling daily files)
- [x] Dependency injection + configuration
- [x] Swagger/OpenAPI documentation

### Phase 2: Triage Pipeline ✅ COMPLETE
- [x] EventsTriageService (classification + scoring)
- [x] Azure OpenAI LLM integration with fallback
- [x] POST /events/triage endpoint
- [x] TriagedEvent persistence
- [x] Anomaly auto-creation (severity ≥5)
- [x] Integration tests

### Phase 3: Resolution Pipeline ✅ COMPLETE
- [x] AnomalyResolutionService (tool orchestration)
- [x] Agentic reasoning (LLM + deterministic fallback)
- [x] 5 operational tools (health, sync, ticket, outreach, escalation)
- [x] POST /anomalies/resolve endpoint
- [x] ResolutionTrace persistence with audit trail
- [x] Integration tests

### Phase 4: Query & Audit Endpoints ✅ COMPLETE
- [x] GET /operational/partners
- [x] GET /operational/anomalies
- [x] GET /operational/resolution-history
- [x] GET /system/logs (array)
- [x] GET /system/logs/stream (SSE)
- [x] GET /health (status check)

### Phase 5: Frontend Integration ✅ COMPLETE
- [x] React 18 dashboard with Vite
- [x] Sidebar navigation (8 sections)
- [x] Anomalies view with resolve button
- [x] Resolutions history display
- [x] System logs viewer
- [x] Partners catalog
- [x] API connection + error handling
- [x] Auto-refresh every 2 minutes

### Phase 6: Optional Enhancements 🔄 PENDING (Optional)
- [ ] Database indexes for query performance (SC-006) - *Optional, see ADR-001*
- [ ] Classification accuracy test suite (SC-012) - *Optional, see ADR-001*
- [ ] Enhanced error scenarios (edge cases)
- [ ] Additional UI polish

---

## How to Run POC

### 1. Start API
```bash
cd src/TrueCommerce.Api
dotnet run
# API runs on http://localhost:5097
# Swagger UI at http://localhost:5097/swagger
```

### 2. Start Frontend
```bash
cd ui/src/TrueCommerce.Web
npm run dev
# UI runs on http://localhost:5173
```

### 3. Demo Walkthrough
1. **Triage Flow**: POST to `/events/triage` with raw event
2. **View Results**: GET `/operational/anomalies` to see created anomaly
3. **Resolve**: POST to `/anomalies/resolve` to trigger agent
4. **Check History**: GET `/operational/resolution-history` to see trace
5. **Live Logs**: Open `/system/logs/stream` to watch SSE stream
6. **Frontend**: Click through dashboard tabs to interact with all endpoints

---

## Test Coverage

**Existing Tests** (97 passing):
- ✅ Unit tests for classifier + scorer
- ✅ Service layer tests (triage + resolution)
- ✅ Repository tests (persistence)
- ✅ Integration tests (endpoints)
- ✅ Tool orchestration tests

**Run Tests**:
```bash
dotnet test --no-build
```

---

## Interview Demo Script

**5-minute walkthrough**:

1. **Show Architecture** (30s)
   - Spec: event → triage → anomaly → resolution → audit
   - Tech: .NET 10, React, SQL Server, Azure OpenAI

2. **Triage Demo** (1min)
   - POST raw event to `/events/triage`
   - Show classification + severity scoring
   - Fallback to deterministic if LLM unavailable

3. **Resolution Demo** (2min)
   - Show anomaly in `/operational/anomalies`
   - Click "Resolve" to trigger agentic workflow
   - Show tool invocations (health check → sync → escalate)
   - Query `/operational/resolution-history` to see trace

4. **Real-time Logs** (1min)
   - Open SSE stream at `/system/logs/stream`
   - Perform an action to see live log entries
   - Show immutable audit trail

5. **Code Structure** (30s)
   - Services layer (clean separation)
   - Tool registry pattern (extensible)
   - Immutable audit trail design

---

## Known Limitations (Documented in ADR-001)

❌ **Out of scope for POC**:
- Load testing and performance validation
- High-volume throughput (1000+ anomalies/day)
- Database index optimization
- Chaos engineering / resilience testing
- Classification accuracy metrics

These are planned for **Phase 2** post-POC.

---

## Deployment Notes

**Local Docker Compose**:
```bash
docker-compose up
# SQL Server + API in containers
# UI runs locally on port 5173
```

**Cloud Deployment**: Deferred to Phase 2

---

## Success Criteria

✅ POC is **interview-ready** when:
1. App runs end-to-end without errors
2. All 6 API endpoints respond correctly
3. Triage + Resolution workflow executes completely
4. Frontend dashboard displays all data correctly
5. SSE log streaming works
6. Demo can be completed in 5 minutes
7. Code is clean and demonstrates patterns

**Current Status**: ✅ **ALL CRITERIA MET - POC IS INTERVIEW-READY**
