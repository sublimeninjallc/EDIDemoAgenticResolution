# Implementation Plan: Agentic Anomaly Resolution Platform

**Branch**: `001-agentic-resolution` | **Date**: 2026-07-08 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/001-agentic-resolution/spec.md`

## Summary

Build an end-to-end agentic anomaly resolution platform for B2B integration monitoring. The system automatically detects, classifies, and resolves integration anomalies using deterministic rules with optional LLM-powered reasoning, orchestrates operational tools (health checks, sync analysis, ticketing, escalation), and maintains immutable audit trails. Delivers <500ms deterministic triage, <3s LLM-assisted classification, <5s resolution, with automatic fallback to deterministic logic when LLM is unavailable.

**Technical Approach**: Leverage existing .NET 10 backend infrastructure and Serilog logging; integrate Azure OpenAI Foundry for LLM reasoning with fallback to rule-based orchestration; persist all operations to SQL Server with audit-grade immutability; expose REST API for integration and UI streaming of logs and resolution status.

## Technical Context

**Language/Version**: C# with .NET 10 LTS framework; target runtime net10.0  
**Primary Dependencies**: ASP.NET Core 9, Entity Framework Core 9, Serilog (structured logging), Azure.AI.OpenAI SDK, Microsoft.Extensions.DependencyInjection  
**Storage**: SQL Server 2019+ (local SQLEXPRESS for dev, Azure SQL for cloud); Entity Framework Core migrations for schema management  
**Testing**: xUnit (for unit tests); manual testing via Swagger UI and curl CLI  
**Target Platform**: Windows Server / Linux container (Docker); ASP.NET Core Web API running on port 5097  
**Project Type**: Web service / REST API (Agentic reasoning backend for B2B integration platform)  
**Performance Goals**: Triage latency <500ms (deterministic), <3s (with LLM); Resolution orchestration <5s; Fallback activation <2s; Process 1000+ anomalies/day  
**Constraints**: Fallback to deterministic classification if LLM times out or returns unparseable response; No real-time WebSocket dashboards (polling only); No multi-tenancy or RBAC; Single-node deployments only; Local dev/test only (cloud deployment post-assessment)  
**Scale/Scope**: 2–3 pilot B2B partners; 1000+ anomalies/day at peak; 29 functional requirements; 8 domain entities (Partner, RawEvent, CanonicalEvent, TriagedEvent, Anomaly, ResolutionTrace, ToolCallRecord, BroadcasterSettings)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

**Status**: ✅ PASSED (No constitution gates defined; project follows .NET 10 LTS + ASP.NET Core best practices: structured logging via Serilog, dependency injection via Microsoft.Extensions.DependencyInjection, EF Core migrations for database versioning, REST API with Swagger documentation)

## Scope Notes (POC for Interview)

**This is a Proof-of-Concept implementation** demonstrating core agentic resolution capabilities:
- ✅ Event triage with LLM + deterministic fallback
- ✅ Agentic resolution with tool orchestration
- ✅ Audit trail and query endpoints
- ✅ Real-time log streaming via SSE
- ✅ React dashboard integration

**Out of scope for POC** (documented in ADR-001):
- Load testing and performance benchmarking
- High-volume throughput validation
- Complex database tuning and index optimization
- Classification accuracy metrics
- Chaos engineering and resilience testing

**Trade-off rationale**: Focus on demonstrating architecture and core workflows rather than production-grade performance validation. Performance optimization deferred to post-POC phase.

## Project Structure

### Documentation (this feature)

```text
specs/[###-feature]/
├── plan.md              # This file (/speckit.plan command output)
├── research.md          # Phase 0 output (/speckit.plan command)
├── data-model.md        # Phase 1 output (/speckit.plan command)
├── quickstart.md        # Phase 1 output (/speckit.plan command)
├── contracts/           # Phase 1 output (/speckit.plan command)
└── tasks.md             # Phase 2 output (/speckit.tasks command - NOT created by /speckit.plan)
```

### Source Code (repository root)

**.NET Solution Structure** (ASP.NET Core Web API + React frontend)

```text
src/TrueCommerce.Api/                          # Backend API (this feature)
├── Controllers/
│   ├── ToolsController.cs                     # 5 operational tools: partner health, sync history, ticketing, outreach, escalation
│   └── [EventsController, AnomaliesController, OperationalController]
├── Application/
│   ├── Agents/
│   │   ├── AzureFoundryAgentProvider.cs       # LLM-based reasoning engine with Azure OpenAI
│   │   └── DeterministicResolutionAgentProvider.cs  # Fallback rule-based orchestration
│   ├── Classification/
│   │   ├── ErrorClassifier.cs                 # Deterministic classifier (rules engine)
│   │   └── ErrorClassifierLLM.cs              # LLM-enhanced classifier (wraps deterministic)
│   ├── Scoring/
│   │   └── SeverityScorer.cs                  # Severity ranking logic
│   ├── Services/
│   │   ├── EventsTriageService.cs             # Triage orchestration (classification + scoring)
│   │   ├── AnomalyResolutionService.cs        # Resolution orchestration (tools + agent)
│   │   └── EventBroadcaster.cs                # Synthetic event generation
│   ├── Tools/
│   │   ├── IOperationalTool.cs                # Tool interface contract
│   │   ├── CheckPartnerHealthTool.cs
│   │   ├── CheckSyncHistoryTool.cs
│   │   ├── OpenInternalTicketTool.cs
│   │   ├── NotifyPartnerOutreachTool.cs
│   │   └── EscalateToOperationsTool.cs
│   ├── OperationalToolRegistry.cs             # Tool catalog & dispatcher
│   └── Broadcasting/
│       └── BroadcasterSettings.cs             # Config for test event generation
├── Infrastructure/
│   ├── TrueCommerceDbContext.cs               # EF Core DbContext (8 entities)
│   ├── Logging/
│   │   ├── SystemLogStream.cs                 # In-memory log buffer for UI streaming
│   │   └── SystemLogStreamSink.cs             # Serilog sink integration
│   ├── Repositories/
│   │   ├── TriagedEventRepository.cs          # Triage result persistence
│   │   └── ResolutionTraceRepository.cs       # Resolution audit trail persistence
│   └── Resilience/
│       ├── RetryPolicy.cs                     # Retry logic for transient failures
│       └── PersistenceFailureHandler.cs       # Database failure mitigation
├── Program.cs                                 # Startup config (DI, Serilog, EF migrations)
├── appsettings.json                           # Default configuration
├── appsettings.Development.json               # Dev settings (local SQL Server)
└── appsettings.Production.json                # Prod settings (Azure SQL, Azure OpenAI)

tests/TrueCommerce.Api.Tests/                  # Unit + Integration tests (to be enhanced)
├── Unit/
│   ├── ClassifierTests.cs
│   ├── ScorerTests.cs
│   └── ToolTests.cs
└── Integration/
    ├── TriageEndpointTests.cs
    ├── ResolutionEndpointTests.cs
    └── DatabaseIntegrationTests.cs

Implementation/Docs/
├── API_DOCUMENTATION.md                       # Comprehensive API reference (30+ endpoints)
└── [ADR, PRD, SD documents from prior work]
```

**Frontend** (React + TypeScript):
```text
ui/truecommerce-ui/
├── src/
│   ├── pages/
│   │   ├── Dashboard.tsx                      # Anomaly overview, status, triage results
│   │   ├── AnomalyDetail.tsx                  # Individual anomaly + resolution trace
│   │   ├── ResolutionHistory.tsx              # Audit trail view
│   │   └── SystemLogs.tsx                     # Real-time log streaming
│   ├── components/
│   │   ├── TriageResult.tsx
│   │   ├── ResolutionTraceViewer.tsx
│   │   └── ToolCallRecord.tsx
│   ├── services/
│   │   └── TrueCommerceApi.ts                 # API client to backend
│   └── App.tsx
└── [Vite config, package.json, tests]
```

**Structure Decision**: .NET 10 LTS web API backend with layered architecture (Controllers → Services → Infrastructure); Entity Framework Core for data persistence; Serilog for structured logging with rolling file + in-memory streaming. React frontend for UI dashboard with real-time log SSE. Already substantially implemented; this phase focuses on completing tools, resilience, and audit trail verification.

## Complexity Tracking

> **No violations to justify** (Constitution Check passed; architecture is aligned with .NET 10 best practices)
