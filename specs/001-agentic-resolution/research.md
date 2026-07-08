# Research Phase Output: Technology & Design Decisions

**Date**: 2026-07-08 | **Feature**: Agentic Anomaly Resolution Platform | **Branch**: 001-agentic-resolution

## Overview

This document records the technology and architecture decisions for the Agentic Anomaly Resolution Platform. All decisions are based on:
1. Existing codebase implementation (Issues #55, #46 completed; substantial infrastructure already built)
2. Assessment-phase constraints (local dev/test, 2-3 pilot partners, <30-day timeline)
3. .NET 10 LTS + ASP.NET Core 9 as platform standard
4. Production-ready patterns: structured logging, resilience, audit traceability

**No NEEDS CLARIFICATION items remain** from technical context. All technology choices are justified below.

---

## Technology Decisions

### 1. Language & Runtime: C# with .NET 10 LTS

**Decision**: Use C# targeting net10.0 (LTS release with 3-year support until Nov 2026)

**Rationale**:
- Already standardized in TrueCommerce stack (existing backend at net10.0)
- Mature ecosystem for web APIs, ORM, and cloud integrations
- Azure-native tooling (Azure.AI.OpenAI SDK is first-class, not third-party wrapper)
- Type safety + compile-time checks reduce runtime anomalies in agentic loops

**Alternatives Considered**:
- Python (FastAPI): Faster initial dev, but would fork from existing .NET codebase and require duplicate infrastructure (logging, DI, resilience patterns already built in C#)
- TypeScript/Node.js: Would create separate backend; existing React UI can call .NET API via HTTP, no need to replicate backend

**Decision**: PROCEED with C# (.NET 10)

---

### 2. Web Framework: ASP.NET Core 9 Web API

**Decision**: Use ASP.NET Core 9 (included in .NET 10) for REST API and dependency injection

**Rationale**:
- Already in use (Program.cs, appsettings patterns, middleware)
- Built-in support for: structured logging (Serilog integration), DI (Microsoft.Extensions.DependencyInjection), migrations (EF Core with SQL Server)
- Async/await first-class support for LLM I/O operations (crucial for <3s LLM latency with concurrency)
- Swagger/OpenAPI auto-generation from endpoint metadata (Issue #46 already integrated)

**Alternatives Considered**:
- Minimal APIs with raw HTTP: Simpler scaffolding but loses typed route binding, dependency injection, and middleware support needed for logging + resilience
- gRPC: Overkill for B2B integration use case; REST + JSON is standard industry pattern for these systems

**Decision**: PROCEED with ASP.NET Core 9

---

### 3. Data Persistence: SQL Server + Entity Framework Core 9

**Decision**: Use SQL Server 2019+ (local SQLEXPRESS for dev, Azure SQL for prod) with EF Core 9 ORM

**Rationale**:
- SQL Server already deployed and tested locally (docker-compose setup from Issue #34)
- EF Core provides: automatic migrations, LINQ queryability, change tracking for audit trails
- 8 entities with relationships (Partner → RawEvent → CanonicalEvent; TriagedEvent → Anomaly → ResolutionTrace → ToolCallRecord) suit relational schema well
- Audit-grade immutability: EF Core can enforce append-only (no UPDATE/DELETE) via stored procedures or application logic

**Alternatives Considered**:
- PostgreSQL: More flexible JSON support, but no performance advantage for this schema; would require Azure Database for PostgreSQL in prod
- MongoDB: Document-oriented would complicate triage history queries (need to filter by PartnerId, Classification, Severity); denormalization would create audit trail sync problems
- Cosmos DB: Azure-native, but JSON/document model not aligned with relational schema, and compliance reporting is harder

**Decision**: PROCEED with SQL Server + EF Core 9

---

### 4. Structured Logging: Serilog with Rolling Daily Files

**Decision**: Use Serilog with file sink (rolling daily) + in-memory sink for UI streaming + console output

**Rationale**:
- Serilog already integrated (Program.cs, Issue #46 added Swagger integration)
- Structured logging (timestamp, level, source, message, enrichment) essential for anomaly debugging
- Rolling daily files with 14-day retention meets compliance requirement for audit trail
- In-memory sink (SystemLogStream) enables real-time UI streaming via `/system/logs/stream` SSE endpoint
- Enrichment (machine name, environment) automatic via Serilog.Enrichers packages

**Alternatives Considered**:
- Application Insights: Azure-native, but costs extra; local dev becomes harder without Azure; Serilog file fallback still needed
- ELK Stack: Overkill for assessment phase; requires deployment of Elasticsearch, Logstash, Kibana
- Rolling files only (no Serilog): Loses structure; grep-based queries are fragile and slow

**Decision**: PROCEED with Serilog (file + in-memory sink)

---

### 5. LLM Integration: Azure OpenAI Foundry

**Decision**: Use Azure OpenAI Foundry endpoint (optional; fallback to deterministic rules if unavailable)

**Rationale**:
- Azure OpenAI provides: gpt-4, gpt-35-turbo, deployment isolation, regional redundancy
- Foundry pattern (Azure OpenAI on your data) enables RAG (retrieve-augmented generation) for partner-specific context (future phase)
- Cost predictable (per-token billing, not per-request)
- Issue #55 already fixed Azure OpenAI integration (api-key header, simplified endpoint URL)
- 30s timeout + fallback ensures <3s latency even if LLM is slow (falls back to deterministic at ~2s)

**Alternatives Considered**:
- OpenAI API (public): Slightly cheaper, but no data residency guarantees; not suitable for B2B compliance
- Claude API (Anthropic): Great reasoning, but would introduce third-party dependency; Azure OpenAI already negotiated/budgeted
- Hugging Face models (open-source): Requires GPU infrastructure (K80/A100) for reasonable latency; assessment-phase budget too constrained

**Decision**: PROCEED with Azure OpenAI Foundry (with deterministic fallback)

---

### 6. Resilience: Retry + Fallback Pattern

**Decision**: Implement retry policy (max 3 attempts, exponential backoff) + deterministic agent fallback

**Rationale**:
- Retry addresses transient failures (network hiccup, database briefly unavailable) without escalation
- Deterministic fallback activates if: LLM times out, returns unparseable response, or is misconfigured
- <2s fallback activation keeps resolution latency <3s total
- Existing infrastructure: RetryPolicy class + PersistenceFailureHandler already in codebase

**Alternatives Considered**:
- Circuit breaker only (fail-fast): Leaves user without resolution; forces all anomalies to escalation
- Retry forever (no fallback): Violates P95 latency (<5s resolution); can't guarantee completion
- Retry + queue to async processing: More complex; assessment phase doesn't have time for async job management

**Decision**: PROCEED with Retry + Fallback

---

### 7. Operational Tools: HTTP-based Tool Adapters

**Decision**: Invoke operational tools (health check, sync history, ticketing, outreach, escalation) as HTTP calls with 5s timeout per tool

**Rationale**:
- Tools are external services/APIs; HTTP is standard integration pattern
- 5s timeout per tool + sequential orchestration = max 25s for 5 tools (but agent selects 2-3, so typical <5s resolution)
- Mocked implementations for dev/test: deterministic responses, no external dependencies needed during assessment
- Tool registry pattern (OperationalToolRegistry) decouples agent from tool implementations; easy to add real tool bindings later

**Alternatives Considered**:
- Parallel tool invocation: Faster but increases complexity (coordination logic, race conditions on anomaly updates); sequential is simpler and meets <5s target
- Internal tool implementations (no HTTP): Would require embedding third-party libraries (partner API SDKs, ticketing system APIs); fragile and hard to test

**Decision**: PROCEED with HTTP-based tools, sequential invocation, mocked for assessment

---

### 8. Testing Strategy: Unit + Integration Tests

**Decision**: Prioritize unit tests for classification/scoring logic + integration tests for API endpoints (manual testing via Swagger for now)

**Rationale**:
- Classification accuracy (85% deterministic, 90% LLM) is critical; requires test suite with labeled test cases
- API contract tests ensure `/events/triage`, `/anomalies/resolve`, `/tools/*` return correct JSON shape
- Manual Swagger testing sufficient for assessment phase; automation can be improved post-assessment
- xUnit + Moq already standard in .NET ecosystem; existing test files can be extended

**Alternatives Considered**:
- Test-driven development (write tests first): Ideal in theory, but assessment-phase timeline doesn't permit; existing implementation is mostly done
- 100% code coverage goal: Diminishing returns after 85%; edge cases and error paths can be tested manually post-assessment
- Selenium UI tests: Out of scope; React UI is simple polling-based dashboard (no complex interactions)

**Decision**: PROCEED with unit + integration tests, 85% coverage target

---

## Design Patterns

### Event Sourcing for Audit Trail

**Pattern**: Append-only persistence (no UPDATE/DELETE on triage or resolution records)

**Why**: Immutable audit trail is non-negotiable for compliance; enables root-cause analysis and dispute resolution

**Implementation**: 
- TriagedEvent records are INSERT-only
- ResolutionTrace + ToolCallRecord are INSERT-only
- Anomaly record allows UPDATE (status change to "Escalated", "Resolved") with UpdatedAtUtc timestamp
- Retries create new records, not updates

---

### Fallback with Graceful Degradation

**Pattern**: LLM-enhanced classification with deterministic fallback

**Why**: Production systems can't rely on external APIs; must degrade gracefully

**Implementation**:
- ErrorClassifierLLM wraps ErrorClassifier (strategy pattern)
- If LLM unavailable, ErrorClassifierLLM delegates to deterministic classifier
- Agent provider (AzureFoundryAgentProvider) checks LLM config; if missing, uses DeterministicResolutionAgentProvider
- Timeout trigger: If LLM request >3s, cancel and use deterministic (preserves <5s resolution SLA)

---

### Tool Registry & Dispatcher

**Pattern**: Registry pattern for tool catalog; agent selects tools by name

**Why**: Decouples agent reasoning from tool implementation; enables mocking and future extensibility

**Implementation**:
- OperationalToolRegistry manages IOperationalTool implementations
- Agent returns tool_calls (JSON with tool_name, parameters)
- ToolCallOrchestrator iterates tool_calls, dispatches via registry, captures responses
- Tools can be: HTTP adapters (prod), mock stubs (dev/test), or internal implementations (future)

---

## Open Questions (Resolved)

None. All technical decisions are aligned with existing codebase and spec requirements.

---

## Next Phase: Data Model & Contracts

See [data-model.md](data-model.md) for entity schema and field definitions.

See [contracts/](contracts/) for API endpoint specifications and request/response schemas.
