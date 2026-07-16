# Architectural Decision Record

## Purpose

I use this document to record the architecture tradeoffs that I want available to the agent team and the reviewer. The SD describes the solution shape; this file explains why I chose it and what I intentionally did not include in the assessment implementation.

## Decision Summary

| Decision Area | Selected Choice | Not Used In Assessment Build | Why |
| --- | --- | --- | --- |
| Application shape | Modular monolith | Microservices | The assessment is time-boxed and local-first. A modular monolith keeps the runtime understandable, testable, and easier to run on a standard laptop. |
| Option split | Option 1 = AI-assisted triage; Option 2 = agentic resolution | Two full independent products | Option 1 is a bounded intelligence layer that feeds Option 2. I avoid duplicating workflows and test matrices. |
| Messaging | Event-driven design with direct application flow and local persistence | Redpanda / Kafka / Service Bus as required infrastructure in the assessment build | I keep the solution event-driven, but I do not add a broker to the assessment build because the local run must stay simple, fast to implement, and deterministic. For a fully distributed production system, I would reintroduce brokered messaging and choose Kafka, Azure Event Hubs, or Service Bus based on the final deployment architecture. |
| UI visibility | React over persisted application data | Direct broker UI integration | The reviewer sees triage, traces, and message state in the app. I do not expose broker internals in the assessment build. |
| UX layout | Responsive web dashboard with mobile-friendly breakpoints | Native mobile app or mobile-first workflow | The review surface needs to work on a laptop first, but responsive layout gives me a cleaner experience on smaller screens without building a separate mobile app. I do not add a separate mobile application to the assessment scope. |
| AI provider | Azure AI Foundry hosted agent or model deployment | Local LLM / local model provider | I do not have local LLM capacity on this machine, so I use Foundry as the runtime agent/model provider. The app still keeps a deterministic fallback path for validation and failure handling, but the reasoning path itself is Foundry-backed. When any flow degrades to the deterministic engine, the UI raises an explicit fallback popup so degradation is never silent. |
| Runtime contracts | Versioned prompt metadata, structured output schemas, and deterministic fallback reasons | Unstructured model replies | The app needs stable schemas so the agent and triage layers can be validated and tested without guessing. |
| Persistence | SQL Server locally; Azure SQL target | Cloud database not required for the local run | Local SQL Server proves the architecture and supports the local run. Azure SQL remains the target architecture. |
| Data generation | One synthetic event per request, deterministically cycling seven scenario types (bulk available via count parameter) | Large generated warehouse or fixed multi-event batches | One-by-one generation mirrors how operational events really arrive, lets the reviewer follow each event through triage, anomaly, and agentic resolution individually, and keeps each LLM resolution inside the demo deployment's rate limit. |
| Frontend state | React component state and an NSwag-generated typed client | Redux / TanStack Query on the first pass | The UI workflow is narrow, so extra client-state tooling would add explanation cost without proving the architecture. |
| API typing | OpenAPI plus NSwag client generation | Hand-written client layers only | Typed contracts reduce drift and help the UI stay small. NSwag is the standard client-generation path for the React app so the frontend stays synchronized with the API contract. |
| Naming convention | PascalCase for .NET types, DTOs, endpoints, database objects, and JSON payloads | Mixed naming styles or per-layer naming drift | A single convention keeps the repo easier to read under time pressure and avoids translation overhead between layers. |
| Security | Single local user, policy-gated tools, redaction, audit trace | Roles, Entra ID, required SSO in the assessment build | I need a bounded, reviewable workflow that protects sensitive data and keeps agent behavior explainable while staying local-first. |
| Observability | Serilog with enrichment and a local OpenSearch sink | Console-only logs | The walkthrough needs searchable, structured traces that make request, tool, and fallback behavior easy to inspect. |
| Documentation | In-app documentation plus README and design docs | Uploading the PRD or SD into the app | The app should expose its own operational help surface, not mirror the design artifacts. |
| CI/CD | Minimal GitHub Actions workflow if time allows; README strategy either way | No CI explanation | The assessment explicitly values CI/CD mindset. I show it with a small pipeline or a written strategy. |
| Testing | Unit and integration tests for triage and resolution endpoints | Happy-path-only tests | The evaluated outcome depends on fallback, error handling, and contract validation, not just the success path. |
| Deployment | Local Docker Compose for the assessment | Required Azure deployment for the local run | Local execution is the safest way to prove the core behavior under time pressure. |
| POC Scope & Trade-offs | Defer performance testing, load testing, accuracy metrics, indexing, and chaos engineering | Performance-grade optimization in assessment build | The POC's goal is to demonstrate architectural patterns and core workflows, not production-grade performance. This trade-off allows focus on clean implementation, tool orchestration, agent reasoning, and interview-ready walkthrough. Performance optimization is planned for Phase 2. |

## Detailed Decisions

### ADR-001: Use a Modular Monolith

I use one deployable API application with internal boundaries for triage, resolution, persistence, tools, and provider adapters.

I do not split the assessment into microservices because that would add orchestration overhead, more moving parts, and more places for failure without improving the evaluated result.

### ADR-002: Make Option 1 AI-Assisted Triage

I use AI-assisted triage for Option 1 so the incoming raw data can be normalized, classified, and scored before Option 2 runs.

I do not make Option 1 a full agentic workflow because the assessment already has a stronger agentic use case in Option 2. I keep Option 1 bounded so it supports, rather than competes with, the main deliverable.

### ADR-003: Keep Option 2 as the Agentic Workflow

I reserve the agentic loop for Option 2.

I want the agent to select tools, apply policy, produce a trace, and escalate when needed. I do not spread agentic behavior across the whole app because that would blur the architectural boundary and make testing less focused.

### ADR-004: Avoid Required Brokered Messaging

I do not make Redpanda, Kafka, or Service Bus part of the assessment build.

I still model the solution as event-driven. The difference is that the assessment implementation uses direct application flow and persistent local state instead of a brokered transport layer.

I considered brokered streaming because it is the usual answer in a distributed integration platform, but it would consume time on setup, debugging, and environment wiring without improving the evaluated result. For this assessment, the app can prove the event-driven behavior without a broker.

For a production distributed deployment, I would revisit the messaging layer and choose the broker based on the target environment. Kafka is the natural fit when the platform standardizes on distributed event streaming. Azure Event Hubs or Service Bus fit better when the deployment standard is Azure-managed messaging. The final choice would depend on whether the production architecture optimizes for streaming, durable commands, dead-letter handling, or managed operations.

### ADR-005: Use SQL Server Locally and Azure SQL as the Target

I use SQL Server locally because it is already available on my machine and supports fast local iteration.

I keep Azure SQL as the architectural target because it matches the cloud direction of the assignment, but I do not require cloud deployment for the walkthrough.

### ADR-006: Use React with a Small Typed Client

I use React, TypeScript, Vite, and an NSwag-generated typed client for the UI.

I do not use Redux or TanStack Query on the first pass because the workflow is small enough that component state is sufficient. I avoid adding state-management overhead that does not help the assessment.

### ADR-007: Use NSwag for React Client Generation

I use NSwag to generate the typed API client for the React app.

I do not hand-author the React client against the API contract because NSwag reduces drift, speeds up implementation, and keeps the frontend aligned with the backend response and request shapes.

### ADR-008: Use PascalCase Consistently

I use PascalCase for .NET classes, properties, DTOs, endpoint names, and database object names.

I use PascalCase for JSON payload property names as well so the API, DTOs, and generated client stay visually aligned.

I do not mix ad hoc naming across layers because that adds friction during implementation and review. I prefer a single readable convention for this assessment.

### ADR-009: Make Azure AI Foundry the Runtime Agent Provider

I keep Azure AI Foundry behind the provider abstraction, but I use it as the runtime AI provider for the assessment build.

I do not have local LLM capacity available for this build, so I use Foundry to host the agent or model deployment that powers the app. That gives me a consistent runtime path and avoids inventing a local-model fallback that I cannot support on this machine.

I still keep the application code agent-agnostic so the workflow, tool policy, and persistence model do not hard-code one model vendor into business logic. The runtime provider is Foundry, but the orchestration boundary remains clean.

I version prompt templates, model versions, fallback reasons, and structured output schemas so the runtime can be tested and replayed deterministically.

### ADR-010: Keep Security Bounded and Explicit

I use a single local user with full access for the assessment build, plus policy checks, redaction, and audit traces.

I do not implement roles, Entra ID, or required single sign-on in the assessment build because those integrations would add time and setup cost. I do not allow uncontrolled side effects because the agent should never be able to invent outcomes or act on sensitive data without guardrails.

The production-ready methods I would use later are Microsoft Entra ID, OpenID Connect, OAuth 2.0, JWT bearer tokens for APIs, cookie-based auth for the web app, and policy-based authorization or claims-based access control.

For the local assessment run, I scope authentication out entirely rather than build a login page for a single local reviewer: no session, no cookie, no credential check on any endpoint. CORS stays restricted to the local web origin. A single-reviewer local walkthrough gets no real security value from a login screen, so that time went into the agentic workflow instead — the production path above is the intended real design, not something the local build approximates.

### ADR-011: Expose Documentation in the Frontend

I expose application documentation through the UI as curated, app-owned content.

Beyond the app's own operating guidance, endpoint summary, and glossary, I also render the assignment's source documents (Technical Interview Prompt, PRD, SD, ADR) directly in the app on a Deliverables page, fetched live from the `assignment/` folder so there is no copy to drift out of sync.

### ADR-012: Keep CI/CD Lightweight but Visible

I include a minimal GitHub Actions workflow if time allows and document the pipeline strategy in the README either way.

I do not make CI/CD a blocker for the assessment build because the assessment focuses first on the local build, tests, and architecture.

### ADR-013: Keep the walkthrough Local and Deterministic

I seed a small deterministic data set and run the application locally in Docker Compose.

I do not generate a large synthetic warehouse or force a cloud runtime because that would add noise and risk without improving the evaluated core behavior.

I keep the broadcaster on a database-backed interval with explicit start and stop controls so the demo can replay events without extra infrastructure.

### ADR-014: Keep Messaging as a Future Option

I keep messaging abstract so I can add brokered transport later if the scope expands.

I do not use brokered streaming in the assessment build because the local run does not need it to prove the required outcome, and I want to keep the implementation fast, deterministic, and easy to explain.

This does not change the architectural intent. The design remains event-driven, and a fully distributed production version would likely use Kafka or an Azure messaging service depending on the final deployment topology, operational ownership, and throughput requirements.

### ADR-015: Defer Performance Testing and Optimization to Phase 2

I defer the following items to the post-POC phase:
- Load testing and performance benchmarking scenarios
- Classification accuracy metrics
- Complex database indexing strategy
- Chaos engineering and resilience testing

The POC's goal is to demonstrate architectural patterns, core workflows, tool orchestration, and agent reasoning, not production-grade performance validation. These deferrals allow focused effort on clean implementation, end-to-end integration (API + Frontend + Database), and interview-ready walkthrough and documentation.

**Why this trade-off**: The assessment build prioritizes demonstrating the conceptual architecture and working implementation over performance characteristics. Performance validation, optimization, and resilience testing require significant instrumentation, load generation, and profiling work that would delay core functionality delivery without improving the evaluated architectural result.

**Accepted risks**:
- No performance SLA validation in the assessment build
- No production-grade optimization applied
- No load-testing evidence for scalability claims

**Mitigation strategy**:
- Performance optimization and testing is planned for Phase 2 (post-POC)
- System architecture is already designed to support performance tuning
- Database indexes can be added without code changes
- Tool orchestration and agent policies are structured for extensibility

**Future work in Phase 2**: Once the POC is accepted, performance testing will be added with k6 scenarios, database indexing strategy, profiling instrumentation, and scalability validation for production deployment targets.

### ADR-016: Local Development Uses Native SQL Server, Not Docker Containers

I use a native local SQL Server instance for development and assessment runs, not Docker containerization for the database layer.

**Why this approach**: Container overhead impacts local development experience significantly. For a local development and assessment environment with deterministic synthetic data, native SQL Server provides:
- Faster startup times (immediate availability vs. container initialization)
- Lower memory footprint (no container runtime overhead)
- Simpler debugging (direct host access to database files and logs)
- Better iteration speed during development and demo preparation

**Trade-off**: The production architecture will use containerized SQL Server or Azure SQL. However, for local development, the performance cost of containerization outweighs the benefit of environment parity, especially when the assessment data is small and deterministic.

**Mitigation strategy**:
- Production deployment uses containerized/cloud SQL (Azure SQL)
- Connection string is environment-based, same code works against both
- Migrations are tested against both local and cloud SQL
- Schema is kept simple enough that the dev/prod gap is minimal

**Implementation**: API connects to `localhost\SQLEXPRESS` using Windows authentication. This is the standard SQL Server Express instance installed on development machines. No Docker Compose override needed for local runs.


### ADR-017: Generate Synthetic Events One at a Time

I changed the default synthetic data generation from a fixed batch to exactly one event per request, with the event type rotating deterministically across calls (offset by the number of events already generated).

I made this change because a one-by-one walkthrough mirrors how operational events actually arrive: the operator generates a single event, watches it get triaged, sees the anomaly appear, and follows the agent's resolution trace for that one case before moving to the next. A pre-built batch hides the lifecycle that the assessment is meant to demonstrate.

The rotation cycles seven scenarios in a fixed order — inventory sync, purchase order, shipment, invoice, EDI 997 acknowledgement, connection timeout, and authentication failure — so consecutive clicks walk every anomaly class, including one that auto-resolves and one that escalates to a human.

Single-event pacing also keeps each agentic resolution inside the demo LLM deployment's rate limit, so the live LLM path stays exercised instead of tripping into fallback.

Bulk generation remains available for tests and load scenarios through an explicit `count` query parameter (`POST /admin/generate-events?count=10`, clamped to 50).

### ADR-018: Agentic-First Runtime with Explicit Fallback Notification

I made the live LLM path (Azure AI Foundry, gpt-5.4-mini) the default runtime for local development, with the API key held in .NET user-secrets so no credential exists in the repository.

I keep the deterministic rules engine as the always-available degradation path, but I surface every fallback explicitly: the resolution response records the true `FallbackReason`, the batch triage response reports whether any auto-resolution fell back, and the UI raises a popup telling the operator that a result was rules-produced rather than LLM-reasoned. Silent degradation previously masked a broken LLM integration; visible degradation keeps the system honest about which brain produced each decision.

Tests and containers force the deterministic provider so suites stay fast, offline, and repeatable regardless of local credentials.
