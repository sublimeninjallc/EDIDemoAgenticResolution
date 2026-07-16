# Agentic Anomaly Resolution Platform

## Solution Design Document

**Document Purpose:** Architecture solution design for a technical assessment  
**Architecture Owner:** Principal Architect  
**Role Framing:** I am accountable for solution direction, implementation quality, and delivery governance  
**Assessment Context:** System design, production-ready implementation, modern AI integration, testing rigor, and delivery workflow  
**Primary Use Case:** Agentic Anomaly Resolution  
**Supporting Capability:** Intelligent Event Monitoring and Triage  
**Target Stack:** .NET 10 LTS, ASP.NET Core Web API, C#, EF Core code-first, SQL Server, React, TypeScript, Vite, Azure/Snowflake target architecture, Docker, GitHub Actions, AI-assisted delivery. The backend and data stack stay Microsoft-first; React is the only non-.NET runtime surface.  
**Document Status:** Draft 0.4 - Design document  
**Prepared Date:** July 6, 2026  

---

## Document Control

| Field | Value |
| --- | --- |
| Document Type | Solution design document |
| Source Artifact | Markdown document in `assignment/Agentic_Anomaly_Resolution_SD.md` |
| Intended Audience | Architecture reviewers, engineering leaders, implementation team, and delivery stakeholders |
| Review Format | Architecture review with working implementation walkthrough |
| Primary Assessment Deliverable | Use Case Option 2: Agentic Anomaly Resolution |
| Supporting Architectural Layer | Use Case Option 1: Intelligent Event Monitoring and Triage |
| Key Positioning | Option 2 is the selected product use case; Option 1 is the event intelligence foundation required to make Option 2 reliable |
| Implementation Goal | Working ASP.NET Core REST API, working React UI, SQL Server persistence, tests, Dockerfile, CI workflow, architecture diagram, and tradeoff documentation |
| Future Package | Industry-standard solution document for an agentic development cycle |
| Repository Workflow | GitHub issues, small scoped commits, ADRs, AI-assisted implementation with human review gates |
| Discovery Companion | Stack discovery and evidence are maintained separately in `assignment/Agentic_Anomaly_Resolution_PRD.md` |
| Document Workflow | Maintain Markdown first; generate presentation or Word/PDF artifacts only after the architecture content is stable |

---

## Diagram Index

Jump straight to a visual instead of reading top to bottom:

- [Data Model Diagram](#data-model-diagram) — every table and relationship in one ER diagram
- [Local Run Topology](#local-run-topology) — what actually runs in Docker Compose today
- [Cloud-Ready Topology](#cloud-ready-topology) — the required end-to-end diagram: disparate systems → ingestion → Snowflake → AI service
- [Assessment Implementation Architecture](#assessment-implementation-architecture) — as-built module map: endpoints, tools, persistence, UI
- [Resolution Sequence](#resolution-sequence) — request-by-request flow through triage and agentic resolution
- [Option 1 → Option 2 Pipeline](#how-option-1-supports-option-2) — how the two use cases chain together

---

## Architecture Positioning

I select **Agentic Anomaly Resolution** as the primary use case because silent partner sync failures create downstream operational, analytical, and financial risk. In a B2B integration environment, the absence of an expected document, acknowledgement, file, or sync event can be as important as an explicit error.

I include a minimal **Event Intelligence and Triage** layer because an agent cannot responsibly resolve anomalies from raw, inconsistent platform signals alone. The agent needs normalized event context, severity, remediation hints, source evidence, and fallback metadata before it can choose tools or recommend action.

I separate the architecture into three concerns:

- **Event intelligence:** normalize disparate EDI/API/file/ERP signals into canonical events.
- **Agentic resolution:** reason over trusted context, call approved tools, apply policy, and record the resolution trace.
- **Analytical history:** stream canonical operational events toward Snowflake for reporting, trends, and model improvement.

I run the implementation locally for reliability, but I structure it as production-ready software: typed contracts, modular services, tests, deterministic fallback, structured logging, containerization, ADRs, and a replaceable provider abstraction that points to Azure AI Foundry for runtime reasoning.

### Solution Shape

This is a modular monolith, not a microservice system.

I keep the runtime in one deployable API application with internal modules for triage, resolution, persistence, tools, and agent orchestration. That choice keeps the walkthrough simpler to explain, easier to run locally, and faster to validate under time pressure. I still preserve boundaries, interfaces, and adapters so the code can evolve toward services later if the product scope ever needs it.

### Codebase Layers

I split the repository into explicit layers so the implementation stays readable:

- backend API for endpoints, orchestration, persistence, validation, and Foundry provider integration;
- frontend React application for the operational dashboard, alerts, broadcaster controls, and documentation view;
- shared contracts for DTOs, validation shapes, and response models;
- tests for unit, integration, and contract validation;
- infra/configuration for Docker, compose, and GitHub Actions;
- docs for the PRD, SD, ADR, delivery model, and spec-driven implementation flow.

That separation gives me a clean backend/frontend boundary without turning the solution into microservices.

### Local Prerequisites

I expect the following prerequisites on my machine before implementation:

- .NET 10 SDK.
- Node.js 22 or compatible LTS for the React toolchain only.
- npm.
- Docker Desktop with Compose support.
- Local SQL Server Developer or Express instance, or a SQL Server container if I prefer a fully containerized setup.
- `sqlcmd` for quick database checks and scripted setup.
- Git.
- A browser for local UI and OpenAPI review.
- NSwag for OpenAPI client generation and React client standardization.

I already have the core toolchain available on this machine, including Docker, .NET 10 SDK, Node/npm, SQL Server Express, and `sqlcmd`. That means I can use local SQL Server directly instead of forcing a database container.

### Mock and Seed Data Plan

I create synthetic data in a small, deterministic shape so the full flow can be demonstrated end to end without inventing a large warehouse.

I seed these categories:

- partner master data for two representative trading partners:
  - one marketplace / retail partner profile;
  - one ERP-connected partner profile;
- raw inbound events in at least three source shapes;
- anomaly records that cover missing acknowledgements, delayed files, mapping failures, and connector timeouts;
- sync history snapshots that support severity and trend decisions;
- mock tool responses for partner health, sync history, and ticketing;
- analytical export rows that simulate the Snowflake handoff.

I keep the seed set reproducible. I want tests, UI Walkthroughs, and agent traces to run against the same inputs every time.

### Issue Determination Model

I determine what needs to be resolved from the relationship between expected behavior and observed behavior.

The main signals are:

- expected document or sync cadence;
- actual arrival time or missing arrival;
- partner tier;
- document type;
- source system health;
- historical success rate;
- validation or mapping failures;
- acknowledgement state;
- timeout or retry state.

The issue set for the walkthrough stays deliberately small and deterministic:

- missing acknowledgement;
- missing inventory sync;
- mapping failure;
- delayed file arrival;
- connector timeout;
- partner endpoint degradation.

Option 1 turns those signals into a canonical triage record. Option 2 consumes that triage record and decides whether to resolve, escalate, or defer. So the data defines the scenarios, the rules define the detection logic, and the agent decides the response.

### End-to-End EDI Flow

I model the flow as a single repeatable path:

1. A trading partner sends an EDI document, API event, or file-based update.
2. The ingestion layer normalizes the payload into a canonical event.
3. The triage layer classifies the event, scores severity, and identifies missing or delayed signals.
4. The agent layer uses the triage context plus tool calls to decide whether to resolve, escalate, or defer.
5. The trace stores evidence, actions, and reasoning summaries.
6. The analytical path exports canonical history for reporting and continuous improvement.

### API Contract Plan

I keep the contract surface small and explicit.

#### Option 1: Event Intelligence and Triage

`POST /events/triage`

Purpose:
- accept one or more raw events;
- normalize the payload;
- classify the event;
- score severity;
- return a canonical triage result.

Request shape:
- correlation id;
- partner id;
- source system;
- source format;
- raw payload;
- observed timestamp;
- optional metadata.

Response shape:
- normalized event;
- error category;
- severity score;
- remediation hint;
- fallback used flag;
- source evidence;
- model or rule metadata.

#### Option 2: Agentic Anomaly Resolution

`POST /anomalies/resolve`

Purpose:
- accept a triaged anomaly context;
- call approved tools;
- generate a resolution plan;
- return the action summary and trace.

Request shape:
- anomaly id;
- partner id;
- triage result;
- business context;
- optional operator instructions.

Response shape:
- recommended action;
- tool call results;
- escalation decision;
- confidence;
- resolution trace;
- audit metadata.

#### Walkthrough Read Models

`GET /operational/partners`

`GET /operational/anomalies`

`GET /operational/events/{eventId}`

These are read-only convenience endpoints for the UI and the operational walkthrough. They keep the dashboard simple while the core write path stays centered on triage and resolution.

### Canonical Data Contracts

I model the runtime around a small set of contracts:

- `PartnerProfile`
- `RawEvent`
- `CanonicalEvent`
- `TriagedEvent`
- `AnomalyAlert`
- `AnomalyResolutionRequest`
- `AnomalyResolutionResponse`
- `ResolutionTrace`
- `ToolCallRecord`
- `ExportEventRecord`

I keep these contracts stable so the local run, test suite, and future cloud wiring share the same shape.

### Database Design

I use SQL Server with a small operational schema that matches the contracts above. I keep the design narrow so it supports the assessment without turning into a warehouse.

#### Core Tables

| Table | Purpose |
| --- | --- |
| `Partners` | Stores trading partner master data and operational metadata. |
| `RawEvents` | Stores incoming raw payloads before normalization. |
| `CanonicalEvents` | Stores normalized, canonical event records. |
| `TriagedEvents` | Stores triage output, severity, and fallback metadata. |
| `Anomalies` | Stores the active anomaly records shown in the UI. |
| `ResolutionTraces` | Stores resolution plans, tool calls, and audit evidence. |
| `ToolCallRecords` | Stores deterministic or model-guided tool invocation records. |
| `BroadcasterSettings` | Stores the walkthrough broadcaster cadence and active state. |

#### Data Model Diagram

```mermaid
erDiagram
    PARTNER ||--o{ RAW_EVENT : originates
    PARTNER ||--o{ CANONICAL_EVENT : owns
    PARTNER ||--o{ TRIAGED_EVENT : owns
    PARTNER ||--o{ ANOMALY : owns
    PARTNER ||--o{ RESOLUTION_TRACE : owns
    RAW_EVENT ||--o| CANONICAL_EVENT : "normalizes to"
    CANONICAL_EVENT ||--o{ TRIAGED_EVENT : "classified as"
    TRIAGED_EVENT ||--o{ ANOMALY : "escalates to"
    ANOMALY ||--o{ RESOLUTION_TRACE : "resolved by"
    RESOLUTION_TRACE ||--o{ TOOL_CALL_RECORD : invokes
    ANOMALY ||--o{ AUDIT_LOG : "audited by"
    TRIAGED_EVENT ||--o{ AUDIT_LOG : "audited by"

    PARTNER {
        guid Id PK
        string PartnerCode
        string PartnerName
        string PartnerTier
        string SourceSystem
        bool IsActive
    }
    RAW_EVENT {
        guid Id PK
        guid PartnerId FK
        string CorrelationId
        string EventType
        string PayloadJson
        string PayloadHash
        guid CanonicalEventId FK "nullable"
        string Status "Pending or Triaged"
        string Description "nullable, human-readable summary"
    }
    CANONICAL_EVENT {
        guid Id PK
        guid PartnerId FK
        guid RawEventId FK
        string CorrelationId
        string DocumentType
        string NormalizedPayloadJson
        string NormalizedSummary
    }
    TRIAGED_EVENT {
        guid Id PK
        guid CanonicalEventId FK "nullable"
        guid PartnerId FK
        string CorrelationId
        string ErrorCategory
        int Severity
        string RemediationHint
        bool FallbackUsed
        string ModelName
        string PromptVersion "nullable"
        decimal Confidence
        string EvidenceJson
    }
    ANOMALY {
        guid Id PK
        guid PartnerId FK
        guid TriagedEventId FK
        string CorrelationId
        string AnomalyType
        string Title
        string Status "legacy: set once at creation, not authoritative"
        string ResolutionStatus "Open, Resolved, or Escalated -- the authoritative UI state"
        string ResolutionOutcome "nullable"
        int Severity
        datetime DetectedAtUtc
        datetime ResolvedAtUtc "nullable"
        guid CurrentResolutionTraceId FK "nullable"
    }
    RESOLUTION_TRACE {
        guid Id PK
        guid AnomalyId FK
        guid PartnerId FK
        string ResolutionState
        string RecommendedAction
        string EscalationDecision
        decimal Confidence
        string TraceSummary
        string ModelName
        string PromptVersion "nullable"
        datetime StartedAtUtc
        datetime CompletedAtUtc "nullable"
    }
    TOOL_CALL_RECORD {
        guid Id PK
        guid ResolutionTraceId FK
        string ToolName
        string ToolAction
        string RequestJson
        string ResponseJson
        bool Succeeded
    }
    AUDIT_LOG {
        guid Id PK
        guid AnomalyId FK "nullable"
        guid TriagedEventId FK "nullable"
        guid PartnerId FK
        string CorrelationId
        string EventType
        string LlmPromptSent "nullable"
        string LlmResponseReceived "nullable"
        string ToolName "nullable"
        bool Success "nullable"
        datetime ExecutedAtUtc
    }
```

`BroadcasterSettings` is a standalone singleton config row (walkthrough cadence, enabled flag) with no foreign keys, so it is omitted from the diagram above. Every table also carries the shared `CreatedAtUtc` / `UpdatedAtUtc` audit columns, omitted from the diagram for readability.

Two fields are worth calling out because they are easy to misread from the names alone: `Anomaly.Status` is a legacy field written once at creation (and by the escalation tool) — the UI and API read `Anomaly.ResolutionStatus` as the authoritative state (`Open` / `Resolved` / `Escalated`). `RawEvent.Description` and the `PromptVersion` fields on `TriagedEvent`/`ResolutionTrace` were added after the initial schema pass and are nullable so historical rows stay valid.

#### Data Contract Rules

- I keep entity names and DTO names aligned with the schema names.
- I keep request DTOs small and explicit.
- I keep response DTOs focused on what the UI needs to render and what the trace needs to audit.
- I store request and response payload snapshots as JSON text where the trace requires evidence.
- I do not over-normalize the assessment schema into unnecessary lookup tables.
- I keep nullable fields only where the workflow really allows missing values.
- I use PascalCase JSON property names so DTOs and payloads stay aligned across the stack.

#### Shared Columns

I use the same audit pattern across tables via a common `AuditedEntity` base: `Id`, `CreatedAtUtc`, `UpdatedAtUtc`. `CorrelationId` and `SourceSystem` appear on the tables where they apply, shown per-table in the [data model diagram](#data-model-diagram) above.

#### Naming Rules

- I use `PascalCase` for table names, column names, and .NET entity names.
- I keep the EF Core entity names aligned with the table names.
- I keep API JSON payloads in `PascalCase`.
- I use stable names for foreign keys and indexes so migration output stays readable.

#### Indexing And Relationships

Table relationships are shown in the [data model diagram](#data-model-diagram) above. I keep indexes focused on lookup and Operational Paths:

- partner id
- correlation id
- status
- severity
- observed timestamp
- created timestamp

#### Seeder Shape

I seed the database with:

- 2 partners
- 8-12 raw events
- 4-6 anomalies
- 10-20 historical sync rows
- 3-5 tool call examples
- 1 broadcaster settings row

#### Database Creation Plan

I create the database with EF Core code-first migrations.

The first migration creates:

- the locked tables above;
- primary keys on every table;
- foreign keys for the relationships;
- indexes for partner, correlation, severity, status, and timestamp lookups;
- seeded reference rows for the assessment scenarios.

The repo will include:

- the DbContext;
- entity classes;
- `IEntityTypeConfiguration<>` classes;
- initial migration;
- a seed initializer for deterministic synthetic data.

#### Swagger And OpenAPI Standards

I document the API with XML comments and typed examples before implementation.

- I add `summary`, `remarks`, and response descriptions to each controller action.
- I include success and failure response codes.
- I document request and response DTOs with clear property names.
- I show example payloads for `/events/triage`, `/anomalies/resolve`, and the walkthrough read endpoints.
- I keep the OpenAPI output stable so NSwag can generate the React client from it.
- I document validation errors, fallback behavior, and resolution trace responses.

#### Implementation Readiness Check

Before I start code generation, I want the following locked:

- database table names
- DTO names
- endpoint names
- Swagger summaries
- XML comment conventions
- seed data shape
- broadcaster config fields

### Current Solution Decisions

I keep the implementation intentionally bounded:

- **Frontend:** React, TypeScript, Vite, component state, and an NSwag-generated typed API client.
- **Frontend exclusions:** no Angular implementation, no Redux, and no TanStack Query for the first version.
- **API client generation:** NSwag is the standard typed client-generation path for the React app so the frontend stays synchronized with the backend API contract.
- **Backend:** .NET 10 LTS, C#, ASP.NET Core Web API, REST endpoints, OpenAPI/Swagger, and dependency injection.
- **Persistence:** EF Core code-first with SQL Server locally and Azure SQL as the operational cloud target.
- **local run:** Docker Compose with API, UI, SQL Server, synthetic data, and mock/fallback AI behavior. I evaluated Redpanda as a visibility/transport layer, but I am reducing the assessment build to React-only visibility over persisted application data.
- **Sample data:** small deterministic in-code fixture set, not a large generated dataset.
- **Production-ready expectation:** I run the solution locally, but the code structure, tests, logging, error handling, configuration, Docker packaging, ADRs, and CI workflow stay production-style.
- **AI behavior:** Foundry-hosted agent or model reasoning for classification and tool calling behind replaceable adapters, with deterministic fallback and auditable traces.
- **Snowflake:** target analytics architecture only for the technical exercise; local run uses mock export or simulated analytical ingestion.
- **Delivery priority:** the goal is to make the local application work well first; Azure deployment, managed logging/messaging, and future cloud hardening stay out of the first implementation pass, but the Foundry-backed runtime provider remains part of the planned implementation path.
- **CI/CD:** I include a minimal GitHub Actions workflow that runs restore/build/test as the QA gate, and I document the pipeline strategy in the README either way; any deployment job is separate and only added if time remains. Azure DevOps remains a compatible enterprise delivery target.
- **Messaging model:** the architecture is still event-driven, but the assessment build does not use a brokered message bus. I model message flow in the diagrams and contracts, then keep the local implementation direct and deterministic for speed and simplicity. A fully distributed production deployment would likely reintroduce Kafka or an Azure messaging service depending on the final environment.
- **Spec-driven execution:** I use GitHub Spec Kit in my local VS Code environment to turn the approved spec into plan items and GitHub issues before I hand execution to the swarm.
- **GitHub gates:** I plan the assessment build to expose GitHub Actions quality gates for build, tests, and security checks so the repo shows the same control points I would want in a production delivery pipeline.
- **Alerts and notifications:** the local run surfaces anomaly and security alerts in the UI. I do not send email in the assessment build. A production notification adapter could use SendGrid or a comparable service later.
  - **Operational broadcaster:** I include a configurable synthetic event broadcaster that can replay or emit events on a timer, controlled from the UI and stored in the database, so the end-to-end flow can be demonstrated without external systems.
- **Foundry runtime shape:** I use an Azure AI Foundry project with a deployed hosted agent or model endpoint as the AI runtime for the app. The API calls that endpoint through a provider abstraction, passes triage context and tool policy, and stores the response trace locally. The Foundry deployment is the reasoning engine; the .NET app remains the orchestration layer.
- **Document workflow:** keep the Markdown document as the source of truth until the design is stable.

### Naming And Pattern Rules

I keep the implementation boring and predictable:

- I use `PascalCase` for .NET types, DTOs, controllers, services, entities, and database objects.
- I keep JSON payloads in `PascalCase` so the API, DTOs, and generated client stay aligned.
- I keep route names stable and descriptive, such as `/events/triage` and `/anomalies/resolve`.
- I use small service, adapter, factory, strategy, and validator patterns rather than heavy abstractions.
- I do not add complexity scoring, auto-refactoring loops, or code-metric optimization work in the assessment build.
- I choose patterns only when they simplify testing, persistence, provider swapping, or UI/API contract stability.

#### Simple Pattern Set

I keep the implementation to a small set of predictable patterns:

- **Adapter** for Foundry, mock AI, mock tools, and future external integrations.
- **Strategy** for triage scoring and resolution decision selection.
- **Factory** for provider selection and synthetic data creation.
- **Options** for configuration binding and environment-driven settings.
- **Validator** for request and response shape checks.
- **Background service** for the synthetic broadcaster.
- **Scoped service** for request-level orchestration and database work.
- **Singleton** only for stateless, shared helpers such as prompt catalogs, immutable reference data, and read-only configuration helpers.

#### DI Lifetime Rules

I keep dependency lifetimes intentional:

- **Singleton**: stateless services, prompt/version catalogs, immutable lookup helpers.
- **Scoped**: DbContext, request orchestration services, resolution handlers.
- **Transient**: validators, mappers, lightweight strategies, and other short-lived helpers.

I do not make the DbContext a singleton. I do not create shared mutable state in singleton services.

### Remaining End-To-End Gaps

Before implementation, I still want the following finalized:

- entity and DTO names for the schema tables and API contracts;
- Swagger XML summary text for each endpoint;
- config variable names for the Foundry endpoint, deployment, and fallback mode;
- Walkthrough login shape and the local access path;
- sample payloads for the two core endpoints and the walkthrough read models;
- UI surfaces for trace, alerts, docs, and broadcaster control;
- first-pass GitHub issue breakdown after Spec Kit.

### Evaluation Criteria Coverage

I map the assessment criteria directly to the architecture and implementation plan:

| Evaluation Criterion | Where I Cover It |
| --- | --- |
| System design thinking | Architecture overview, deployment strategy, runtime boundary, Azure/Snowflake target sections, and diagrams. |
| AI integration | Option 1 AI-assisted triage, Option 2 agentic resolution, Foundry-hosted agent or model deployment, tool registry, and trace model. |
| Code quality and best practices | Modular monolith, typed contracts, structured logging, explicit error handling, clean API boundaries, and readable DTOs. |
| Testing rigor | Unit and integration tests for `/events/triage` and `/anomalies/resolve`, plus deterministic fallback and contract validation. |
| Prompt versioning and graceful degradation | Provider metadata, prompt/model version metadata, deterministic fallback behavior, and schema validation. |
| Tradeoff documentation | Separate ADR file plus a short architecture options section in this document. |
| Environment and constraints | Local-first runtime, standard-laptop compatibility, no GPU requirement, Docker Compose, and local SQL Server support. |

### Final Expected Deliverables

I deliver the assessment as a local-first, production-shaped package:

1. I provide the architecture diagram and strategy showing data flow from partner systems through ingestion, triage, resolution, and analytical export.
2. I implement the core AI endpoint for Option 2 and the AI-assisted triage path for Option 1 with deterministic synthetic data.
3. I include robust unit and integration tests for the API endpoints and the fallback paths.
4. I include a Dockerfile and Docker Compose setup so the solution can run locally on a standard laptop.
5. I include a GitHub Actions workflow that gates the build with restore/build/test, and I document the CI/CD strategy in the README if I do not have time to add the file itself.
6. I document the agentic delivery operating model, synthetic roles, and GitHub Project workflow in a separate delivery doc.
7. I keep the code in a public repository with a clear commit history and reviewable increments.
8. I provide app-owned documentation in the frontend so the reviewer can inspect the runtime without needing the PRD or SD inside the app.
9. I keep the tradeoff record in a separate ADR file.

I will track implementation work in the public repository `https://github.com/sublimeninjallc/TrueCommerce` and the project board `https://github.com/users/sublimeninjallc/projects/1` once I begin creating issues.

### Runtime Boundary

I keep the runtime split into two functional halves:

- **Option 1 generates and normalizes data.** It accepts raw EDI, API, webhook, ERP, or file inputs, then emits canonical triage results.
- **Option 2 consumes triaged context.** It takes the canonical event and anomaly context, calls tools, and produces the resolution trace.

I can use the same UI to visualize both halves because the dashboard is only a presentation layer. The UI can show raw payloads, normalized events, triage output, anomaly details, resolution actions, and audit traces in one place.

I do not need functions or a broker to make the concept valid. I keep both halves inside one modular monolith and call internal services directly. I treat Redpanda or Kafka-compatible streaming as a future architecture option, not part of the assessment implementation.

---

## 1. Executive Summary

Enterprise B2B integration platforms operate in a domain where reliable data exchange is mission critical. Orders, invoices, shipment notices, inventory signals, and partner syncs must move across many systems, formats, ERPs, marketplaces, and trading partners. In this environment, missing syncs and integration failures are not only technical defects; they can create downstream financial exposure, delayed fulfillment, compliance risk, and customer support burden.

I am proposing an **Agentic Anomaly Resolution Platform** that detects silent partner sync failures, enriches them with operational context, reasons over the likely cause and business impact, invokes resolution tools, and records an auditable trace of every action. The primary assessment deliverable is **Use Case Option 2: Agentic Anomaly Resolution**. I include a minimal **Event Intelligence and Triage layer** because agentic resolution depends on normalized event context, severity scoring, and graceful degradation when the LLM is unavailable.

My design intentionally separates:

- **Event intelligence:** normalize inconsistent operational signals, classify errors, score severity, and produce remediation hints.
- **Agentic resolution:** reason over anomalies, call operational tools, take approved actions, and maintain a resolution trace.
- **Analytical lake:** stream canonical operational events to Snowflake on Azure for reporting, analytics, model improvement, and customer-facing intelligence.

This approach satisfies the assignment while showing principal-level architecture judgment: bounded contexts, domain vocabulary, tradeoff clarity, observability, testing rigor, and controlled AI adoption.

Production-ready does not mean provisioning every cloud dependency for the assessment. It means I write the local implementation as code another engineer could inherit: clear boundaries, typed contracts, structured logging, deterministic tests, robust error handling, validated model outputs, configuration hygiene, containerization, and explicit tradeoff documentation.

---

## 2. Assignment Interpretation

The prompt asks me to choose one of two use cases:

1. **Intelligent Event Monitoring and Triage:** ingest semi-structured error data, extract context, classify errors with an LLM, assign severity, return structured remediation, and handle LLM failures.
2. **Agentic Anomaly Resolution:** receive anomaly alerts, use LLM reasoning with tool calling, invoke at least three tools, and maintain a resolution trace.

### Selected Direction

I focus the primary implementation on **Use Case Option 2: Agentic Anomaly Resolution**.

I also include a minimal implementation of the Option 1 capability as a supporting layer. This is not a second unrelated scope item. It is a foundational dependency: an autonomous anomaly resolver needs reliable event context before it can reason responsibly.

### Rationale

Silent partner sync failures are often discovered through missing, delayed, or failed operational events. I avoid letting a resolution agent reason directly over raw, inconsistent payloads from acquired platforms. I make the agent reason over normalized context produced by a deterministic and testable event intelligence layer.

I define this boundary:

- **Option 2 is the product use case.**
- **Option 1 is the internal intelligence substrate.**

### How Option 1 Supports Option 2

I am not attempting to build two full independent products. I implement **Option 2 end-to-end** and include the **minimum Option 1 capability required** to make the agentic workflow safe, explainable, and testable.

My architecture framing is:

> I select Option 2, Agentic Anomaly Resolution, as the main deliverable. I include the minimum Option 1 capability, Event Monitoring and Triage, because an agent cannot safely resolve anomalies without normalized event context, severity, remediation hints, and fallback behavior.

This is an architecturally stronger position than calling an LLM directly from raw error events. I show that agentic automation needs a trusted context layer, deterministic fallback behavior, clear data contracts, and operational auditability.

| Option 1 Output | Used By Option 2 For |
| --- | --- |
| Normalized event | Gives the agent consistent input across acquired platforms, EDI gateways, ERP connectors, APIs, and SFTP jobs. |
| Error category | Guides the agent's initial diagnosis and tool selection. |
| Severity score | Determines whether the agent may recommend automated action, create a ticket, or require human escalation. |
| Remediation hint | Becomes the initial plan or hypothesis for the agent to validate through tools. |
| Fallback status | Tells the resolver whether the triage result came from the LLM or deterministic fallback logic. |
| Source evidence | Supports the final resolution trace without exposing hidden chain-of-thought. |
| Prompt/model metadata | Supports repeatability, regression testing, and future model evaluation. |

I end with a clean pipeline:

```mermaid
flowchart LR
    raw[Raw operational signals]
    opt1["Option 1: Event Monitoring & Triage<br/>normalize · classify · score"]
    ctx[Normalized event, severity,<br/>remediation hint, fallback metadata]
    opt2["Option 2: Agentic Anomaly Resolution<br/>tool calls · action · trace"]
    out[Resolution trace &<br/>escalation decision]

    raw --> opt1 --> ctx --> opt2 --> out
```

### Industry-Standard Design Approach

I complete the design before implementation. I plan the implementation work through GitHub Project issues and follow these architecture practices:

- Define bounded contexts before writing code.
- Define API contracts and data contracts before building UI behavior.
- Separate operational state from analytical event history.
- Keep AI/model calls behind replaceable adapters.
- Validate all model outputs against typed response contracts.
- Make fallback behavior deterministic and testable.
- Store audit evidence and reasoning summaries, not hidden chain-of-thought.
- Treat Snowflake as the analytical target, not the active incident-resolution database.
- Keep the local run reliable by using synthetic data, mock tools, and mock/fallback AI mode.
- Use ADRs for technology choices, scope boundaries, and tradeoffs.
- Use GitHub Project issues to move from architecture to implementation in small, reviewable slices.

---

## 3. Business Context

The reference domain is a global supply chain integration platform powered by EDI, API connectivity, ERP integrations, event-driven operations, and AI-assisted automation. The platform connects internal systems, external trading partners, marketplaces, and operational teams across a secure integration network.

Agentic AI is relevant in this domain because support, onboarding, mapping, partner operations, and exception handling all involve repetitive investigation, contextual decision-making, and auditable action. Intelligent automation should reduce operational complexity, accelerate issue resolution, and help customers operate at scale.

### Business Problem

Expected daily data syncs from major enterprise partners occasionally fail silently. When failures are not detected and resolved quickly, downstream analytics, reporting, replenishment, fulfillment, and customer operations can become unreliable.

### Business Goals

- Reduce mean time to detect and resolve missing partner syncs.
- Reduce manual triage across thousands of partners.
- Improve operational confidence for Tier1 and high-volume partners.
- Preserve an auditable record of AI-assisted decisions and actions.
- Feed normalized operational telemetry into Snowflake for analytics and continuous improvement.

---

## 3.1 Technology Direction

I keep the implementation stack intentionally concise in this design document. Technical discovery details and stack rationale are maintained in `assignment/Agentic_Anomaly_Resolution_PRD.md`.

| Layer | Selected Technology |
| --- | --- |
| Frontend | React, TypeScript, Vite, component state, NSwag-generated typed client |
| API | .NET 10 LTS, C#, ASP.NET Core Web API, OpenAPI/Swagger |
| Persistence | EF Core code-first, SQL Server locally, Azure SQL target |
| Local runtime | Docker Compose, synthetic data, mock/fallback AI mode |
| AI integration | Agent provider abstraction, Foundry-hosted runtime agent/model, structured outputs, tool calling, deterministic fallback |
| Cloud target | Kubernetes or Azure Container Apps, Kafka-compatible event streaming, durable command queue abstraction, Azure SQL, Azure Key Vault, OpenSearch or managed logging equivalent |
| Analytics target | Snowflake on Azure for analytical event history, reporting, trends, and model improvement |
| Delivery | GitHub Project for planning, GitHub Actions for QA-gated restore/build/test, optional deployment job, Azure DevOps as enterprise target |

This stack is selected because it fits the assessment requirements without unnecessary implementation cost:

- it supports a production-style API, UI, persistence, messaging, and observability model;
- it scales cleanly from a local run to a lean Azure deployment when that path is enabled;
- it keeps cloud dependencies optional during the assessment;
- it uses technologies that are common enough in enterprise integration work to reduce explanation overhead;
- it leaves room for the team to swap providers, brokers, and managed services later without changing the core business workflow.

The main design decision is not the framework list; it is the architecture boundary I create:

- operational decisions and active traces live in the operational platform;
- analytical history flows to Snowflake;
- model calls are replaceable dependencies;
- every automated action is bounded by policy, fallback behavior, and auditability.

My local environment is the execution target for the assessment, but it models production concerns explicitly:

- one-command startup;
- deterministic synthetic data;
- replaceable infrastructure adapters;
- environment-based configuration;
- no secrets committed to source control;
- health checks and structured logs;
- endpoint tests and core domain tests;
- Dockerfile and CI workflow.

---

## 4. EDI and Domain Primer

### EDI

Electronic Data Interchange is the computer-to-computer exchange of business documents in standardized electronic formats. Common examples include purchase orders, invoices, acknowledgements, and advance shipment notices.

In this type of integration environment, EDI matters because it allows trading partners to exchange structured business transactions without manual rekeying, emails, spreadsheets, or custom one-off integrations.

### Common EDI Transaction Examples

| Term | Meaning | Business Relevance |
| --- | --- | --- |
| EDI 850 | Purchase Order | Buyer sends an order to a supplier. |
| EDI 855 | Purchase Order Acknowledgement | Supplier confirms, rejects, or modifies an order. |
| EDI 856 | Advance Ship Notice | Supplier communicates shipment details before delivery. |
| EDI 810 | Invoice | Supplier requests payment for goods or services. |
| EDI 846 | Inventory Inquiry/Advice | Partner communicates inventory availability or inventory status. |
| EDI 997 | Functional Acknowledgement | Receiver confirms whether an EDI transaction was syntactically accepted. |

### Supported Integration Formats

I assume a multi-format integration environment. I do not couple anomaly detection or agentic resolution to a single EDI standard, file shape, or API schema.

| Format / Standard | Typical Use | Design Handling |
| --- | --- | --- |
| ANSI X12 | North American EDI transactions such as 850, 855, 856, 810, 846, and 997. | Extract transaction set, control numbers, trading partner identifiers, document status, and acknowledgement state. |
| EDIFACT | International EDI transactions across industries and regions. | Normalize message type, partner identifiers, references, dates, and status into the canonical event model. |
| EANCOM | GS1 retail/supply-chain subset of EDIFACT. | Preserve retail/supply-chain semantics while mapping to canonical event fields. |
| Tradacoms | Legacy UK retail EDI. | Treat as a legacy document source requiring partner-specific mapping and translation metadata. |
| XML / GS1 XML | XML-based business documents and web-oriented integrations. | Validate schema, parse document type, extract references, and normalize into canonical events. |
| REST API / Webhook JSON | Modern partner callbacks and platform events. | Validate JSON schema, enforce idempotency, capture correlation ids, and normalize status events. |
| SFTP / Flat File / CSV | Scheduled batch drops, inventory files, legacy exports, and partner data feeds. | Monitor file arrival, parse expected records, detect missing files, and emit canonical events. |

I include representative synthetic samples rather than full production parsers. The important design goal is to prove the normalization boundary:

```text
Partner-specific format
  -> parser or adapter
  -> canonical event
  -> event triage
  -> anomaly resolution agent
  -> resolution trace
```

### Key Domain Terms

| Term | Definition |
| --- | --- |
| Trading Partner | A business entity that exchanges documents or operational data with another business through EDI, API, file transfer, or another integration method. |
| Partner Sync | A scheduled or event-driven data exchange between systems for a specific partner. |
| Event | Any operational signal emitted by a platform, connector, workflow, or integration. Example: sync completed, file received, transform failed. |
| Error | An event that indicates a failed or degraded operation. Example: invalid schema, authentication failure, timeout. |
| Anomaly | A meaningful deviation from expected behavior, including absence of an expected event. Example: no successful sync from a Tier1 partner in 24 hours. |
| Mapping | Transformation logic that converts a partner-specific document format into a canonical/internal model or ERP-ready format. |
| Translation | Conversion between EDI/data formats, standards, or partner-specific schemas. |
| Control Number | Identifier used to correlate EDI messages, groups, interchanges, and acknowledgements. |
| Acknowledgement | Confirmation message that indicates receipt, syntactic acceptance, business acceptance, rejection, or requested changes. |
| Remediation | A suggested or executed action intended to reduce or resolve operational impact. |
| Resolution Trace | An auditable sequence of reasoning summaries, tool calls, results, decisions, and final status. |

---

## 5. Scope

### In Scope for Assessment

- ASP.NET Core REST endpoint for batch event triage.
- ASP.NET Core REST endpoint for agentic anomaly resolution.
- Mock operational tools for the agent to invoke.
- Deterministic fallback behavior when LLM calls fail.
- Structured request and response models.
- Unit and/or integration tests.
- Dockerfile for the .NET API and React UI.
- Basic CI workflow.
- Architecture diagram and strategy.
- Load testing strategy.
- GitHub issue breakdown and ADR-style tradeoffs.
- Production-ready local implementation structure: logging, validation, typed contracts, error handling, configuration, and tests.
- Prompt/model version metadata and graceful degradation behavior.
- Working UI dashboard for Walkthrough and architectural review.
- Local runtime environment with Docker Compose, ASP.NET Core API container, React UI container, and SQL Server container.
- Cloud-ready deployment path using Kubernetes or Azure Container Apps, Kafka-compatible event streaming, durable command queue abstraction, Azure SQL persistence, and Snowflake ingestion.

### Out of Scope for Assessment

- Real customer data.
- Real outbound email or ticketing system integration.
- Production Snowflake deployment.
- Production Azure infrastructure provisioning.
- Full identity and access management implementation.
- Live EDI translation engine.
- Long-term model evaluation platform.

### Future Scope

- Real Kafka-compatible event ingestion.
- Snowpipe Streaming into Snowflake.
- Azure OpenAI or OpenAI Responses API integration.
- Role-based access control.
- Human approval workflow for high-impact actions.
- Continuous evaluation of model and prompt behavior.
- Partner-specific playbooks and policy-as-code.

---

## 5.1 Required Deliverables Coverage Matrix

The assessment prompt has specific deliverables. I explicitly cover each one in the implementation and review package.

| Required Deliverable | How This Solution Covers It | Evidence in Final Package |
| --- | --- | --- |
| System architecture diagram and strategy | Provide target Azure/Snowflake event-driven architecture plus local assessment architecture. | Design document, Mermaid/Draw.io diagram, README architecture section. |
| Show data movement from disparate systems to Snowflake on Azure | Model acquired platforms, EDI gateways, ERP connectors, APIs, and SFTP jobs as event producers flowing through a Kafka-compatible event backbone into Event Intelligence and Snowflake. | Architecture diagram and data flow section. |
| Show how AI service interacts with ecosystem | Show AI service behind triage and anomaly resolution services, with tool registry, policy guardrails, trace storage, and fallback classifier. | Agentic design section, API implementation, trace output. |
| Brief load testing section | Define API, event pipeline, and agent-specific load tests including batch size, concurrency, latency, LLM failure, and queue backpressure. | Load Testing Strategy section. |
| Implement core AI endpoint | Implement `/anomalies/resolve` as the primary agentic endpoint. | ASP.NET Core Web API source code, OpenAPI/Swagger docs, sample request. |
| Generate mock/synthetic data | Provide synthetic partner anomalies, event payloads, partner metadata, and tool responses. | synthetic data module and UI Walkthrough. |
| Robust unit and/or integration tests | Test normalization, severity scoring, fallback behavior, tool orchestration, and endpoint contracts. | Test suite and CI output. |
| Dockerfile | Containerize API and UI. | `Dockerfile`, `docker-compose.yml`. |
| Optional CI pipeline | Add GitHub Actions for lint/test/build. | `.github/workflows/ci.yml`. |
| Version control | Use GitHub repository, small commits, issues, milestones, and ADRs. | Public repo, GitHub Project, commit history. |
| Production-ready code | Apply typed contracts, validation, structured logging, controlled errors, configuration hygiene, and modular boundaries. | API implementation, test suite, README, ADRs. |
| Evaluation criteria: system design | Show scalable event-driven target architecture with Azure and Snowflake. | Architecture sections and diagram. |
| Evaluation criteria: AI integration | Use structured LLM output, tool calling, fallback, trace, and prompt/model versioning. | Agent implementation and ADRs. |
| Evaluation criteria: code quality | Modular services, typed schemas, clear errors, logging, configuration, testable adapters. | Code structure and tests. |
| Evaluation criteria: testing rigor | Cover success, failure, fallback, invalid AI response, and high-severity escalation. | Unit/integration tests. |
| Evaluation criteria: prompt versioning and graceful degradation | Store model/prompt version metadata and deterministic fallback status. | Response metadata and ADRs. |
| Evaluation criteria: tradeoff documentation | Use the separate ADR file and the architecture options section. | `Architectural_Decision_Record.md` plus this document. |

---

## 5.2 Local runtime and Deployment Strategy

My Walkthrough proves that the solution works locally while showing a credible path to Azure production deployment.

### Containerization And Deployment

I package the assessment build with Docker.

- I include a Dockerfile for the ASP.NET Core API.
- I include a Dockerfile for the React UI if I containerize the frontend, or I keep the UI served separately during local development if that is faster.
- I use Docker Compose to start the API, UI, and SQL Server together.
- I keep the local build broker-free in the assessment implementation.
- I keep cloud deployment as a documented future path, not a requirement for the walkthrough.

The deployment story is intentionally simple:

1. build the app locally;
2. run the app in Docker Compose;
3. use the UI against persisted application data;
4. publish a GitHub Actions workflow that runs restore, build, and test as the QA gate;
5. add an optional deployment job only if time remains and the environment is ready.

### Local Run Topology

```mermaid
flowchart TB
    user[Architect / Reviewer]
    ui[React + TypeScript + Vite UI<br/>Anomaly list<br/>Partner detail<br/>Triage result<br/>Agent trace]
    api[ASP.NET Core Web API<br/>.NET 10 LTS<br/>OpenAPI / Swagger]
    triage[Event Triage Module<br/>Normalize<br/>Classify<br/>Score severity<br/>Fallback classifier]
    agent[Agentic Resolution Module<br/>Planner<br/>Tool registry<br/>Policy guardrails<br/>Trace recorder]
    db[(SQL Server container<br/>Anomalies<br/>Normalized events<br/>Resolution traces)]
    tools[Mock operational tools<br/>Health check<br/>Sync history<br/>Ticketing<br/>Notification<br/>Escalation]
    ai[LLM adapter<br/>Mock mode first<br/>Provider replaceable]
    export[Mock Snowflake export<br/>Canonical event file/table]

    user --> ui
    ui --> api
    api --> triage
    api --> agent
    triage --> db
    triage --> ai
    agent --> db
    agent --> ai
    agent --> tools
    tools --> agent
    db --> export
```

The local environment is intentionally designed for a standard laptop. No GPU or Snowflake account is required to prove the core behavior, but Azure AI Foundry access is required for the runtime AI provider. The Foundry resource group is `TrueCommerce`, the Foundry resource is `AgenticEnvironment`, and the project is `agentic-anomaly-resolution`. The primary deployed runtime model is `gpt54mini` in `US - Data Zone / Data Zone Standard`.

#### Saved Runtime Configuration

I preserve the non-secret Foundry runtime values so the implementation can reuse them later:

- Resource group: `TrueCommerce`
- Foundry resource: `AgenticEnvironment`
- Project: `agentic-anomaly-resolution`
- Project endpoint: `https://agenticenvironment.services.ai.azure.com/api/projects/agentic-anomaly-resolution`
- Inference base URL: `https://agenticenvironment.openai.azure.com/openai/v1`
- Deployment: `gpt54mini`
- Model: `gpt-5.4-mini`
- Version: `2026-03-17`
- SKU: `DataZoneStandard`

For the assessment, my local environment starts with one command:

```bash
docker compose up --build
```

My API and UI also support a no-cloud fallback path so the live assessment build is not blocked by Azure credentials, network issues, Snowflake availability, or model-provider availability.

### Operational Controls And Alerts

I plan the UI so I can visibly drive the assessment flow.

- I show operational alerts and security alerts in the UI.
- I provide a start/stop control for a synthetic broadcaster so I can replay events on demand.
- I let the broadcaster interval come from a database-backed configuration value so I can change the cadence without code changes.
- I default the walkthrough cadence to about 30 seconds so the reviewer can watch the system react end to end.
- I do not send outbound email in the assessment build.
- I keep email as a future notification adapter, with SendGrid or an equivalent provider as the likely production option.

### Security And QA Gates

I keep GitHub Actions visible as part of the implementation story.

- restore, build, and test run as the core QA gate;
- a security scan job can run alongside the main build gate;
- the scan may be a real dependency audit, secret scan, or policy check depending on what is practical in the assessment window;
- failing checks block merge;
- the repo history shows the exact control points the reviewer expects to see.

### Synthetic Data Strategy

The assignment asks for a small amount of mock or synthetic data within the code to Walkthroughnstrate endpoint behavior. I avoid overbuilding a large sample warehouse. The right target is a compact, deterministic fixture set that proves the architecture:

| Data Type | Target Amount | Purpose |
| --- | --- | --- |
| Trading partners | 2 partners | Show one happy path and one failure or edge case without overbuilding the walkthrough. |
| Raw event samples | 8-12 events | Walkthroughnstrate inconsistent schemas across EDI gateway, ERP connector, webhook, and SFTP/file sources. |
| Anomaly alerts | 4-6 alerts | Cover missing acknowledgement, missing inventory sync, mapping failure, delayed file arrival, and connector timeout. |
| Historical sync records | 10-20 records | Provide enough context for last successful sync, SLA comparison, and trend-based severity. |
| Mock tool responses | 3-5 deterministic tool result sets | Prove tool calling without external dependencies. |
| Snowflake export rows | 5-10 canonical events | Walkthroughnstrate analytical handoff without provisioning Snowflake. |

Recommended fixture scenarios:

1. **Missing acknowledgement:** ANSI X12 EDI 850 received, expected EDI 997 missing after SLA window.
2. **Missing inventory sync:** EDI 846 or flat-file inventory update missing for a Tier1 partner.
3. **Mapping failure:** EDIFACT or XML document fails transformation because of an unmapped partner field.
4. **Delayed file arrival:** SFTP batch file does not arrive during the expected window.
5. **Connector timeout:** ERP connector reports repeated timeout during outbound invoice or shipment update.

I keep the fixtures in code as typed seed data or JSON files loaded at startup. They stay stable so unit tests, integration tests, UI Walkthroughs, and agent traces are repeatable.

### Cloud-Ready Topology

```mermaid
flowchart LR
    sources[Acquired platforms<br/>EDI gateways<br/>ERP connectors<br/>APIs/webhooks<br/>SFTP jobs]
    events[Kafka-compatible event stream<br/>Kafka / Event Hubs Kafka endpoint<br/>High-volume event ingestion]
    triage[Event Intelligence service<br/>Normalize<br/>Classify<br/>Severity<br/>Remediation hints]
    ops[(Azure SQL<br/>Operational state<br/>Active anomalies<br/>Resolution traces)]
    bus[Durable command queue<br/>Service Bus / Kafka retry topics<br/>Retries<br/>Dead-letter handling]
    resolver[Agentic Resolution service<br/>Tool calling<br/>Policy guardrails<br/>Audit trace]
    keyvault[Azure Key Vault<br/>Secrets<br/>Model keys<br/>Connection strings]
    tools[Enterprise tools<br/>Partner health<br/>Sync history<br/>Ticketing<br/>Notification<br/>Human approval]
    snowpipe[Snowpipe Streaming<br/>or staged ingestion]
    snowflake[(Snowflake on Azure<br/>Analytics<br/>Reporting<br/>Trend detection<br/>Model improvement)]
    ui[Operations UI<br/>React dashboard]
    cicd[CI/CD<br/>GitHub Actions for Walkthrough<br/>Azure DevOps enterprise target]

    sources --> events
    events --> triage
    triage --> ops
    triage --> bus
    triage --> snowpipe
    snowpipe --> snowflake
    bus --> resolver
    resolver --> ops
    resolver --> tools
    tools --> resolver
    resolver --> snowpipe
    ui --> resolver
    ui --> triage
    keyvault --> triage
    keyvault --> resolver
    cicd --> triage
    cicd --> resolver
    cicd --> ui
```

### Deployment Types Considered

| Deployment Type | Fit | Reasoning |
| --- | --- | --- |
| Local Docker Compose | assessment build | Fastest, reliable, repeatable, no external credentials required. |
| Kubernetes / AKS | Strong enterprise platform fit | Good fit when the organization standardizes on Kubernetes, Helm, ingress, operators, and platform-owned clusters. |
| Azure Container Apps | Managed container runtime option | Runs containerized APIs, workers, microservices, and event-driven workloads without managing Kubernetes. |
| Azure Container Apps Jobs | Good for finite background processing | Useful for replay, backfill, batch triage, or scheduled partner-health checks. |
| Azure Functions | Alternative for event handlers | Good for small event-triggered functions, but less ideal if the agent service needs richer runtime dependencies. |
| App Service | Possible API hosting path | Simple web/API hosting, but Container Apps aligns better with event-driven agents and workers. |

### Messaging Choice

| Messaging Need | local run | Target Architecture | Reason |
| --- | --- | --- | --- |
| High-volume event ingestion | Synthetic producer or local queue | Kafka-compatible event stream: Kafka, Redpanda, Confluent, or Azure Event Hubs Kafka endpoint | I treat brokered streaming as a future option rather than a required dependency for the assessment build. |
| Durable commands and retries | In-memory queue, Redis, or local queue | Durable command queue: Service Bus, RabbitMQ, or Kafka retry/DLQ topics | Commands need retry, dead-letter, idempotency, and clear failure handling. The exact broker should follow the platform standard. |
| Analytical ingestion | Mock writer/export | Snowpipe Streaming or staged ingestion | Snowflake is the analytical destination, not the active incident system. |

### Persistence Choice

| Data Type | local run | Azure Target | Reason |
| --- | --- | --- | --- |
| Active anomalies | SQL Server container | Azure SQL Database | Operational query/update workload aligned with relational persistence and audit requirements. |
| Resolution traces | SQL Server container | Azure SQL Database | Auditability and API retrieval. |
| Canonical events | SQL Server sample table plus export simulation | Snowflake on Azure | Analytics, reporting, trend detection, model improvement. |
| Raw payload samples | Local fixture files | Blob Storage or data lake staging | Keep raw payloads separate from operational records. |

### Walkthrough Script

1. Open GitHub Project and show issues mapped to deliverables.
2. Start local environment with Docker Compose.
3. Open the UI dashboard.
4. Select a Tier1 partner anomaly: missing daily inventory sync for 24 hours.
5. Show related raw events with inconsistent schemas.
6. Run event triage and show normalized classification, severity, remediation, and fallback metadata.
7. Run agentic resolution.
8. Show tool calls: health check, sync history, ticket creation, partner outreach or human escalation.
9. Show resolution trace with final status and audit summary.
10. Stop the LLM or switch to mock failure mode and Walkthroughnstrate graceful degradation.
11. Explain how the same runtime maps to Kubernetes or Azure Container Apps, Kafka-compatible event streaming, durable command queues, Azure SQL, and Snowflake.

---

## 6. Functional Requirements

### FR-1: Event Triage Endpoint

My system accepts a batch of semi-structured event or error payloads with inconsistent schemas.

My implementation includes a small deterministic batch of synthetic events representing at least three source shapes:

- EDI gateway event;
- ERP connector event;
- API/webhook or SFTP/file event.

My system normalizes events into a canonical internal shape containing at minimum:

- event id
- source system
- partner id or partner name
- timestamp
- event type
- raw message
- extracted context
- classification
- severity score
- remediation suggestion

### FR-2: LLM-Assisted Classification

My system uses an LLM-capable service abstraction to classify errors and propose remediation when available.

My system validates the LLM output against a structured schema before returning it to callers.

### FR-3: Graceful LLM Degradation

If the LLM is unavailable, times out, or returns invalid output, my system falls back to deterministic rules for classification, severity scoring, and remediation.

My response makes degradation visible through metadata.

### FR-4: Anomaly Resolution Endpoint

My system receives an anomaly alert such as "Partner X sync missing for 24 hours" with contextual metadata.

My system produces a resolution trace and final action plan.

### FR-5: Agent Tool Calling

My anomaly resolution agent can invoke at least three operational tools. The assessment implementation includes:

- check partner health status
- check historical sync pattern
- send automated partner outreach
- open internal ticket
- escalate to human

### FR-6: Resolution Trace

My system maintains a trace showing:

- received alert
- context used
- tool calls
- tool results
- reasoning summary
- selected actions
- final status
- escalation state

My trace is suitable for operational review without exposing hidden chain-of-thought. my system records decision summaries and evidence, not private model reasoning tokens.

### FR-7: UI Dashboard

My UI supports a Walkthrough workflow:

- view anomaly queue
- select partner anomaly
- inspect partner context and event triage
- run agentic resolution
- view trace and actions taken
- identify whether human escalation is required

---

## 7. Non-Functional Requirements

| Category | Requirement |
| --- | --- |
| Reliability | Deterministic fallback must preserve basic triage and escalation even when AI is unavailable. |
| Scalability | Architecture must support high-volume event ingestion through event-driven patterns. |
| Observability | Logs, metrics, traces, and audit events must expose system health and resolution outcomes. |
| Security | Sensitive partner/customer data must be minimized in prompts and protected in storage. |
| Maintainability | Business logic must be modular enough for another engineer to inherit. |
| Testability | Core triage, severity scoring, tool orchestration, and fallback paths must be testable without live LLM calls. |
| Auditability | Every automated action must be traceable to input context, tool result, and policy decision. |
| Extensibility | New tools, partner-specific playbooks, and model providers are pluggable. |

---

## 7.1 Production-Ready Implementation Expectations

I can run the assessment entirely from a local development environment. I still treat the implementation as production-ready software in structure and discipline.

| Area | Production-Ready Expectation |
| --- | --- |
| API design | REST endpoints use typed request/response contracts, validation, stable error shapes, and OpenAPI/Swagger documentation. |
| Code organization | Domain logic is separated from controllers, infrastructure adapters, persistence, LLM calls, and mock tools. |
| Configuration | Runtime settings come from environment variables or typed configuration; secrets are not committed. |
| Logging | Structured logs include correlation ids, anomaly ids, tool names, outcomes, and failure categories without leaking sensitive payloads. |
| Error handling | Invalid requests, LLM failures, tool failures, timeouts, and invalid model outputs return controlled responses. |
| AI safety | LLM outputs are schema-validated; fallback behavior is deterministic; side-effecting tool calls are policy-gated. |
| Persistence | EF Core migrations define the operational schema; audit and trace records are queryable. |
| Testing | Unit and integration tests cover triage, severity scoring, fallback behavior, tool orchestration, endpoint contracts, and high-severity escalation. |
| Containerization | Dockerfile builds the API; Docker Compose provides local repeatability with supporting services. |
| CI/CD mindset | GitHub Actions runs restore/build/test and can be mapped to an enterprise CI/CD platform later. |
| Documentation | README, ADRs, and this design document explain run instructions, tradeoffs, assumptions, and extension points. |
| Version control | Work is planned through GitHub Project issues and committed in small, reviewable increments. |

I Walkthroughnstrate production readiness through maintainability and operational discipline, not through provisioning every target cloud service during the assessment. I represent Azure, Snowflake, and external tools through clean adapters, contracts, diagrams, and mock implementations that can be replaced with production integrations.

---

### Testing Requirement

I include robust unit and integration tests for the API surface.

I cover:

- `POST /events/triage`
- `POST /anomalies/resolve`
- request and response contract validation
- deterministic fallback behavior
- tool orchestration
- invalid model output handling
- high-severity escalation

The tests validate the contract and the workflow, not just the happy path. That keeps the walkthrough aligned with the assessment requirement to show production-ready code and not just a working UI.

## 8. Architecture Overview

See the [Diagram Index](#diagram-index) at the top of this document to jump straight to any of them. The diagrams are embedded inline in the sections that explain them, all as Mermaid unless noted:

- option 1 → option 2 pipeline (Section 2);
- data model / ER diagram (Section 5, Database Design);
- local run topology (Section 5.2);
- cloud-ready topology (Section 5.2) — this is the required end-to-end diagram showing data moving from disparate systems through ingestion into Snowflake and how the AI service interacts with the ecosystem;
- assessment implementation architecture (below) — as-built module map, replaces the conceptual/target diagram for "what actually runs";
- agent resolution sequence (Section 10).

The GitHub Project delivery plan is not a diagram embedded here; it is tracked directly in GitHub Project issues, with the narrative summary linked from Section 20.

### Conceptual Architecture

The target end-to-end shape — disparate platforms through a Kafka-compatible backbone into Event Intelligence, Snowflake, and the Agentic Resolution Service — is the [Cloud-Ready Topology](#cloud-ready-topology) diagram below. I do not duplicate it here; the two views were drifting out of sync with each other, and a single canonical target diagram is easier to keep accurate than two.

### Assessment Implementation Architecture

This is the as-built module map for what actually runs today, distinct from the target topology above: which endpoint owns which internal steps, which tools it calls, and what gets persisted.

```mermaid
flowchart TB
    api[ASP.NET Core Web API — .NET 10]

    subgraph triageFlow["POST /events/triage"]
        norm[Schema normalization]
        llmTriage[LLM triage adapter]
        fallback[Deterministic fallback classifier]
    end

    subgraph resolveFlow["POST /anomalies/resolve"]
        policy[Anomaly policy]
        planner[Agent planner]
        registry[Tool registry]
        trace[Resolution trace writer]
    end

    subgraph mockTools["Mock tools"]
        t1[check_partner_health]
        t2[check_sync_history]
        t3[open_internal_ticket]
        t4[notify_partner_outreach]
        t5[escalate_to_operations]
    end

    ef[(EF Core code-first persistence<br/>anomalies · events · traces<br/>tool calls · audit log)]
    ui[React UI<br/>anomaly queue · triage detail · trace timeline]

    ui --> api
    api --> triageFlow
    api --> resolveFlow
    registry --> mockTools
    triageFlow --> ef
    resolveFlow --> ef
```

### Agentic Implementation

I implement the agentic part as a bounded decision layer inside the application, not as an unconstrained chatbot.

The agent:

- consumes the triaged anomaly context;
- selects from an approved tool registry;
- decides whether to resolve, escalate, or defer;
- writes a resolution trace;
- returns a structured action summary to the UI.

The agent does not:

- invent tool outcomes;
- bypass policy checks;
- mutate state without a validated tool result;
- expose hidden reasoning tokens;
- act without a trace.

I keep the agent behind a provider abstraction so the runtime can use deterministic fallback or Azure AI Foundry without changing the application workflow.

---

## 9. Architecture Options

### Option A: Modular .NET API First

Build a modular ASP.NET Core Web API service with clear internal boundaries for event triage, anomaly resolution, tool orchestration, EF Core persistence, and trace storage. Use mock data and mock tools for the assessment while preserving interfaces that can later integrate with Azure and Snowflake.

**Benefits**

- Best fit for the assessment timebox.
- Easy to run locally and review live.
- Walkthroughnstrates production structure without infrastructure overhead.
- Supports robust testing with xUnit, integration tests, dependency injection, and replaceable LLM/tool adapters.

**Tradeoffs**

- Does not prove cloud-scale ingestion directly.
- Snowflake and Azure are represented architecturally, not provisioned.
- Tool integrations are simulated.

### Option B: Cloud-Native Event-Driven Platform

Use Kafka-compatible event streaming, Kubernetes or Azure Container Apps, Snowpipe Streaming, Snowflake, operational storage, durable command queues, and real AI model/tool integration.

**Benefits**

- Closest to enterprise target state.
- Strong scalability and separation of concerns.
- Better alignment with high-volume event ingestion.

**Tradeoffs**

- Too large for a 60-90 minute assessment preparation window.
- More deployment and credential risk.
- Harder for reviewers to inspect quickly.

### Recommendation

Use **Option A for implementation** and present **Option B as the target architecture**.

This Walkthroughnstrates judgment. I deliver a working endpoint, tests, containerization, and clear reasoning while still showing how the design evolves to Kafka-compatible event streaming, Kubernetes or Azure-managed services, and Snowflake once the core domain and behavior are validated.

---

## 10. Agentic Design

### Agent Responsibilities

The runtime agent is not a free-form chatbot. It is a bounded operational agent with a clear objective:

> Given an anomaly alert and partner context, determine and execute the safest next operational steps to reduce resolution latency.

### Resolution Sequence

```mermaid
sequenceDiagram
    autonumber
    actor User as I/Reviewer
    participant UI as React Dashboard
    participant API as ASP.NET Core API
    participant Triage as Event Triage
    participant Agent as Resolution Agent
    participant LLM as LLM Adapter
    participant Tools as Tool Registry
    participant DB as SQL Server

    User->>UI: Select anomaly
    UI->>API: GET /operational/anomalies
    API->>DB: Load anomaly and context
    DB-->>API: Anomaly details
    API-->>UI: Display anomaly
    User->>UI: Run triage and resolution
    UI->>API: POST /events/triage
    API->>Triage: Normalize and classify event
    Triage->>LLM: Request structured classification
    alt LLM available and valid
        LLM-->>Triage: Category, severity, remediation hint
    else LLM unavailable or invalid
        Triage-->>Triage: Deterministic fallback classifier
    end
    Triage->>DB: Store normalized event
    Triage-->>API: Trusted triage contract
    UI->>API: POST /anomalies/resolve
    API->>Agent: Resolve anomaly with triage context
    Agent->>LLM: Build action plan
    Agent->>Tools: Partner health check
    Tools-->>Agent: Tool result
    Agent->>Tools: Sync history lookup
    Tools-->>Agent: Tool result
    Agent->>Tools: Ticket or escalation action
    Tools-->>Agent: Action result
    Agent->>DB: Store resolution trace
    Agent-->>API: Resolution summary and trace
    API-->>UI: Decision, tool calls, confidence, escalation status
```

### Agent Provider Abstraction

I do not hard-code the agent runtime to one cloud provider or one model API. my .NET application owns the business workflow, safety policy, tool registry, persistence, and resolution trace. The AI runtime plugs in through an agent provider abstraction.

```text
IResolutionAgentProvider
  -> ResolveAsync(AnomalyResolutionRequest)
  -> returns AgentPlan, ToolRequests, DecisionSummary, Confidence, ProviderMetadata
```

Provider implementations:

| Provider | Runtime | Use |
| --- | --- | --- |
| Deterministic fallback provider | In-process .NET rules and canned responses | Default test mode, CI, and guaranteed fallback when Foundry is unavailable. |
| Azure AI Foundry provider | Foundry-backed model or agent endpoint | Runtime AI control plane for model access, tracing, evaluation, prompt/model versioning, and governance. |

My application-level contract remains stable regardless of provider:

- inputs are typed and validated;
- tool calls are still mediated by the application tool registry;
- side-effecting actions still pass policy checks;
- resolution traces are still stored in the operational database;
- provider metadata records model, prompt, provider, latency, fallback status, and version information.

This approach keeps my code implementation agent-agnostic while still allowing Azure AI Foundry to be used as the runtime-grade provider.

### Agent Inputs

- anomaly type
- partner name and id
- partner tier
- expected sync cadence
- last known successful sync
- recent triaged events
- source system
- business impact hints
- allowed action policy

### Agent Tools

| Tool | Purpose | Side Effect | Approval Needed |
| --- | --- | --- | --- |
| check_partner_health | Inspect partner/platform health state | No | No |
| check_sync_history | Retrieve recent sync history | No | No |
| open_internal_ticket | Create internal support/engineering ticket | Yes | No for severity >= medium |
| notify_partner_outreach | Send templated external communication | Yes | For high-risk partners in production |
| escalate_to_operations | Notify operations team for review | Yes | No |

### Agent Guardrails

- my agent must use structured tool calls rather than inventing action results.
- my agent must record tool outputs in the trace.
- my agent must not claim a sync was fixed unless a tool result confirms it.
- my agent must escalate when confidence is low or partner tier is critical.
- my agent must use deterministic fallback when model reasoning is unavailable.
- my agent must never expose private chain-of-thought; it records concise reasoning summaries and evidence.

---

## 11. Model Strategy

I separate **build-time AI assistance** from **runtime product agent behavior**. Runtime behavior goes through the Azure AI Foundry-backed agent provider abstraction, not direct model calls spread through business logic.

### Build-Time Agents

| Agent | Recommended Model | Reason |
| --- | --- | --- |
| Architecture Agent | GPT-5.5, high reasoning | Complex architecture tradeoffs, long-context synthesis, design review. |
| Implementation Agent | Codex / GPT-5.3 Codex or GPT-5.5 | Codebase navigation, implementation, refactoring, tests. |
| Test Agent | GPT-5.4 mini or GPT-5.5 depending complexity | Generate test cases and edge cases, then verify manually. |
| Reviewer Agent | GPT-5.5, medium/high reasoning | Identify risks, missing tests, and architectural gaps. |

### Runtime Provider Modes

| Mode | Provider | Reason |
| --- | --- | --- |
| Test / CI | Local deterministic provider | No network dependency, no cost, predictable assertions, stable failure-path testing. |
| Lean local run | Deterministic fallback only | Preserves a working local run while the runtime AI provider stays on Azure AI Foundry. |
| Production target | Azure AI Foundry provider | Provides enterprise model access, agent lifecycle, tracing, evaluations, prompt/model versioning, monitoring, and governance. |

### Runtime Model Selection Criteria

| Runtime Task | Selection Criteria |
| --- | --- |
| Routine classification | Efficient model with strong structured-output reliability and low latency. |
| Agentic anomaly resolution | Stronger reasoning model when tool selection, policy interpretation, or multi-step diagnosis is required. |
| High-severity ambiguity | Highest-quality reasoning model available through the configured provider; critical cases justify latency and cost. |
| Fallback | Deterministic rules when model/provider calls fail, time out, or return invalid structured output. |

I select the provider through configuration:

```text
AgentProvider=Deterministic | LocalModel | AzureFoundry
```

This keeps my application agent-agnostic while allowing a lean local solution and a Foundry-backed runtime path.

I treat the model as a replaceable dependency behind an interface. I version prompt templates, model versions, reasoning settings, and output schemas.

---

## 12. Data Design

### Canonical Event

```json
{
  "event_id": "evt_123",
  "source_system": "edi-gateway-a",
  "partner_id": "partner_001",
  "partner_name": "Walmart",
  "timestamp": "2026-07-06T15:00:00Z",
  "event_type": "acknowledgement_missing",
  "integration_format": "ANSI_X12",
  "document_type": "850",
  "document_name": "Purchase Order",
  "expected_follow_up_document": "997",
  "expected_follow_up_name": "Functional Acknowledgement",
  "control_number": "000034125",
  "correlation_id": "corr_850_000034125",
  "raw_message": "EDI 850 received but expected EDI 997 acknowledgement was not observed inside partner SLA window.",
  "extracted_context": {
    "protocol": "edi_gateway",
    "standard": "ANSI_X12",
    "transaction_set": "850",
    "workflow": "purchase_order_flow",
    "acknowledgement_due_minutes": 30
  },
  "classification": "missing_functional_acknowledgement",
  "severity": 8,
  "remediation": "Check partner acknowledgement status, inspect gateway delivery result, and open an internal ticket if acknowledgement remains missing.",
  "ai_status": "llm_success"
}
```

### Anomaly Alert

```json
{
  "alert_id": "anom_123",
  "partner_id": "partner_001",
  "partner_name": "Walmart",
  "partner_tier": "Tier1",
  "anomaly_type": "missing_expected_acknowledgement",
  "description": "EDI 850 purchase order received but expected EDI 997 acknowledgement is missing.",
  "expected_sync_cadence": "within_30_minutes",
  "last_successful_sync": "2026-07-06T13:00:00Z",
  "source_system": "edi-gateway-a",
  "metadata": {
    "integration_format": "ANSI_X12",
    "document_type": "850",
    "expected_follow_up_document": "997",
    "control_number": "000034125",
    "historical_ack_success_rate": 0.98
  }
}
```

### Resolution Trace

```json
{
  "trace_id": "trace_123",
  "alert_id": "anom_123",
  "steps": [
    {
      "step": 1,
      "type": "tool_call",
      "name": "check_partner_health",
      "result": "partner endpoint degraded"
    },
    {
      "step": 2,
      "type": "tool_call",
      "name": "open_internal_ticket",
      "result": "ticket TC-1024 created"
    }
  ],
  "final_status": "escalated",
  "summary": "Tier1 partner missing expected sync. Health check showed endpoint degradation. Ticket opened and human escalation requested."
}
```

### Implementation Contracts

I lock the following contracts before implementation so the code can be written without inference.

#### Enumerations And Policy Values

- `ErrorCategory`: `MissingAcknowledgement`, `DelayedSync`, `MappingFailure`, `ConnectorTimeout`, `AuthenticationFailure`, `InvalidSchema`, `UpstreamOutage`, `Unknown`
- `PartnerTier`: `Tier1`, `Tier2`, `Tier3`
- `FallbackReason`: `None`, `ProviderUnavailable`, `Timeout`, `InvalidOutput`, `PolicyRejected`, `SchemaValidationFailed`
- `ResolutionStatus`: `Resolved`, `Escalated`, `Blocked`, `Deferred`
- `ToolStatus`: `Succeeded`, `Failed`, `TimedOut`, `Skipped`

Severity scoring stays deterministic:

- base category score: `MissingAcknowledgement = 7`, `DelayedSync = 5`, `MappingFailure = 6`, `ConnectorTimeout = 6`, `AuthenticationFailure = 8`, `InvalidSchema = 8`, `UpstreamOutage = 9`, `Unknown = 4`
- tier modifier: `Tier1 = +2`, `Tier2 = +1`, `Tier3 = 0`
- age modifier: `0-1h = 0`, `1-6h = +1`, `6-24h = +2`, `24h+ = +3`
- recurrence modifier: `repeat once = +0`, `repeat twice = +1`, `repeat 3+ = +2`
- clamp final severity to `0..10`
- auto-escalate when severity is `7+` for `Tier1`, `8+` for `Tier2`, or `9+` for `Tier3`

#### Foundry Runtime Configuration

I use the following configuration keys for the runtime provider:

- `Foundry:Endpoint`
- `Foundry:ApiKey`
- `Foundry:Project`
- `Foundry:Deployment`
- `Foundry:ModelVersion`
- `Foundry:PromptVersion`
- `Foundry:TimeoutSeconds`
- `Foundry:RetryCount`
- `Foundry:FallbackMode`

The local build reads these from environment variables or user-secrets. The local path uses the Foundry endpoint as the runtime provider and switches to deterministic fallback when the provider times out, returns invalid output, or is unavailable.

#### Output Schemas

Triage response requirements:

- `CorrelationId`
- `PartnerId`
- `PartnerTier`
- `Classification`
- `Severity`
- `Remediation`
- `AiStatus`
- `FallbackReason`
- `NormalizedEvents[]`
- `ModelMetadata`

Resolution response requirements:

- `TraceId`
- `AnomalyId`
- `FinalStatus`
- `ActionsTaken[]`
- `ToolsInvoked[]`
- `ReasoningSummary`
- `Escalated`
- `Confidence`
- `FallbackReason`
- `ProviderMetadata`

Invalid model output means the response fails schema validation, omits a required field, returns an unknown enum value, or cannot be parsed deterministically.

#### Fallback Classifier Rules

The deterministic fallback classifier uses the same category table as the structured model path.

- missing acknowledgement -> `MissingAcknowledgement`
- delayed sync or stale timestamp -> `DelayedSync`
- unmapped document or field -> `MappingFailure`
- repeated gateway timeout -> `ConnectorTimeout`
- auth failure -> `AuthenticationFailure`
- malformed payload or schema failure -> `InvalidSchema`
- multiple source systems down -> `UpstreamOutage`
- otherwise -> `Unknown`

Fallback remediation is a short deterministic recommendation based on category and tier. The fallback path must never fabricate tool results.

#### Tool Registry

I keep the tool surface explicit and small:

- `CheckPartnerHealthAsync(PartnerHealthRequest request, CancellationToken cancellationToken)`
- `CheckSyncHistoryAsync(SyncHistoryRequest request, CancellationToken cancellationToken)`
- `OpenInternalTicketAsync(OpenInternalTicketRequest request, CancellationToken cancellationToken)`
- `EscalateToHumanAsync(HumanEscalationRequest request, CancellationToken cancellationToken)`
- `SendPartnerOutreachAsync(PartnerOutreachRequest request, CancellationToken cancellationToken)`

Each tool returns a typed result with `ToolStatus`, a short summary, a correlation id, and a timestamp. Mock tool fixtures mirror the same DTOs so tests can run without external dependencies.

#### Trace Contract

The resolution trace stores:

- `TraceId`
- `AnomalyId`
- `CorrelationId`
- `PartnerId`
- `PartnerTier`
- `StartedAtUtc`
- `CompletedAtUtc`
- `ProviderName`
- `ModelVersion`
- `PromptVersion`
- `FallbackReason`
- `Confidence`
- `FinalStatus`
- `Steps[]`

Each trace step includes:

- `StepOrder`
- `StepType`
- `Name`
- `Status`
- `StartedAtUtc`
- `CompletedAtUtc`
- `Summary`
- `Evidence`

The execution order is fixed: normalize input, classify, score severity, select tools, execute tools, record decision, persist trace, return response.

#### Seed Data And Fixtures

The deterministic fixture set is locked to:

- 2 trading partners: `Walmart` and `Amazon`
- 8-12 raw events
- 4-6 anomaly alerts
- 10-20 historical sync records
- 3-5 deterministic mock tool responses
- 5-10 analytical export rows

The seed records use `Tier1` and `Tier2` in the current walkthrough scope. I keep the fixture data in code or JSON loaded at startup so unit tests and walkthroughs remain repeatable.

#### Repository Layout

I keep the repo structure predictable:

- `Assignment/` for PRD, SD, ADR, delivery model, and spec-flow docs
- `src/TrueCommerce.Api/` for the ASP.NET Core API, domain logic, adapters, and persistence
- `src/TrueCommerce.Web/` for the React UI, generated client, and presentation components
- `tests/` for unit and integration tests
- `README.md` for run instructions, prerequisites, and verification steps

#### NSwag Workflow

I pin the client-generation workflow instead of generating ad hoc.

- OpenAPI is served by the API
- NSwag generates the React client from the OpenAPI document
- the generated client is written to a checked-in source folder under the web app
- the generation command is pinned in the repo tooling manifest or script
- version drift is not accepted; client generation must be repeatable

#### Local Login And Security

I scope authentication out of the assessment build entirely rather than building a login page for a single local user. The API and UI run open on localhost with no session, no cookie, and no credential check on any endpoint, including the admin/reset endpoints.

- no login page, no session cookie, no credential store in the assessment build
- CORS is restricted to the local UI origin
- no roles, no Entra ID, and no required SSO in the assessment build
- the production authentication path below is the intended real-world design; the local build does not implement it, since a single-reviewer local walkthrough gets no security value from a login screen and the time was better spent on the agentic workflow itself

#### Logging And Observability

I route logs through Serilog with the following enrichment fields:

- `RequestId`
- `TraceId`
- `CorrelationId`
- `PartnerId`
- `PartnerTier`
- `Endpoint`
- `ToolName`
- `ProviderName`
- `FallbackReason`
- `Severity`
- `Outcome`
- `ElapsedMs`

I do not log secrets, raw payloads, bearer tokens, or private model reasoning. The local observability target is a searchable OpenSearch container or a compatible sink.

#### Docker Compose Layout

I keep the local compose stack to the minimum services needed to run the walkthrough:

- API on `5097`
- Web UI on `5173`
- SQL Server on `1433`
- OpenSearch on `9200` if local log search is enabled

Each service has a health check, and the API waits for SQL Server before starting migrations. Volume mounts persist database and log data for the demo.

#### Prompt Templates

I use two prompt templates only:

- triage prompt: classify an event batch into the locked schema, return severity, remediation, and fallback metadata
- agent prompt: reason over the triaged anomaly, use approved tools only, return a concise decision summary and traceable actions

Both prompts include:

- provider metadata
- model version
- prompt version
- partner tier
- normalized event context
- allowed tool list

The prompts are versioned and stored with the response trace.

#### Testing And Load Validation

I keep the testing strategy explicit:

- xUnit for unit and integration tests
- test names describe the behavior, not the implementation detail
- test builders create deterministic partner, event, and anomaly fixtures
- the load plan uses a small local script or k6/JMeter equivalent if time permits
- validation targets are latency, fallback behavior, and trace completeness

---

## 13. API Design

### POST /events/triage

Accepts a batch of inconsistent operational events and returns normalized classifications.

Request DTOs:

- `EventsTriageRequest`
- `TriageEventItem`

Primary response fields:

- normalized events
- classification
- severity
- remediation
- ai status
- fallback reason if applicable

Response DTO:

- `EventsTriageResponse`

Sample request:

```json
{
  "PartnerId": "6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01",
  "CorrelationId": "SYNC-20260707-001",
  "SourceSystem": "EDI Gateway",
  "SourceFormat": "X12",
  "ObservedAtUtc": "2026-07-07T14:00:00Z",
  "Events": [
    {
      "EventType": "997Missing",
      "ExternalReference": "PO-10492",
      "RawPayload": "ISA*00*...",
      "Metadata": {
        "TradingPartnerId": "TP-1001",
        "DocumentType": "997"
      }
    }
  ]
}
```

Sample response:

```json
{
  "CorrelationId": "SYNC-20260707-001",
  "PartnerId": "6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01",
  "Classification": "MissingAcknowledgement",
  "Severity": 4,
  "Remediation": "Check partner acknowledgements and gateway delivery status.",
  "AiStatus": "Succeeded",
  "FallbackReason": null,
  "NormalizedEvents": [
    {
      "EventType": "997Missing",
      "SourceFormat": "X12",
      "NormalizedSummary": "Expected 997 acknowledgement not observed within SLA window."
    }
  ]
}
```

### POST /anomalies/resolve

Accepts an anomaly alert and returns an agentic resolution result.

Request DTOs:

- `AnomalyResolutionRequest`

Primary response fields:

- trace id
- final status
- actions taken
- tools invoked
- reasoning summary
- escalation flag
- confidence

Response DTO:

- `AnomalyResolutionResponse`

Sample request:

```json
{
  "AnomalyId": "93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102",
  "PartnerId": "6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01",
  "TriageResult": {
    "Classification": "MissingAcknowledgement",
    "Severity": 4,
    "Remediation": "Check partner acknowledgements and gateway delivery status.",
    "AiStatus": "Succeeded"
  },
  "BusinessContext": {
    "PartnerTier": "Tier1",
    "DocumentType": "997",
    "ExpectedCadence": "Daily"
  },
  "OperatorInstructions": "Escalate if the partner health check fails again."
}
```

Sample response:

```json
{
  "TraceId": "2C7AE8B8-2A5A-4C37-95A0-6F2E9E3D3A11",
  "FinalStatus": "Escalated",
  "ActionsTaken": [
    "Health check reviewed",
    "Sync history reviewed",
    "Ticket opened"
  ],
  "ToolsInvoked": [
    "check_partner_health",
    "check_sync_history",
    "open_internal_ticket"
  ],
  "ReasoningSummary": "Tier1 partner missing expected sync. Health check showed endpoint degradation. Ticket opened and human escalation requested.",
  "EscalationFlag": true,
  "Confidence": 0.91
}
```

### GET /operational/anomalies

Returns synthetic anomaly examples for the UI Walkthrough.

Response DTO:

- `WalkthroughAnomalyListResponse`

### GET /operational/partners

Returns synthetic partner examples for the UI Walkthrough.

Response DTO:

- `WalkthroughPartnerListResponse`

### GET /operational/events/{eventId}

Returns a raw event and its normalized/triaged view for the UI Walkthrough.

Response DTO:

- `WalkthroughEventDetailResponse`

---

## 14. UI Design

My UI should feel like an operational B2B integration tool, not a marketing site.

### Primary Views

- **Anomaly Queue:** filterable list of partner sync anomalies by severity, tier, status, and age.
- **Partner Context Panel:** partner tier, expected cadence, last sync, document type, source system, historical reliability.
- **Event Intelligence Panel:** recent related events, classifications, severity, remediation suggestions.
- **Agent Trace Timeline:** tool calls, evidence, action results, escalation state.
- **Action Summary:** ticket id, outreach status, next review time, owner.

This is a responsive web dashboard, not a separate mobile app. I keep the layout readable on smaller screens, but I do not widen the assessment scope with a mobile build.

### Operational Path

1. Open dashboard.
2. Select a Tier1 partner with missing daily inventory sync.
3. Review recent triaged timeout/authentication events.
4. Run agentic resolution.
5. Watch the agent check health, inspect sync history, open a ticket, and escalate.
6. Show final trace and graceful confidence summary.

### In-App Documentation

I expose application documentation through the frontend so the walkthrough has a built-in reference surface.

I publish app-specific documentation that helps a reviewer understand the runtime without leaving the app:

- overview of the app purpose and workflow;
- endpoint catalog;
- contract summary for triage and resolution payloads;
- Walkthrough instructions;
- glossary of terms;
- local run prerequisites;
- mock-data reset instructions;
- security and safety notes;
- troubleshooting notes.

I also render the assignment's own source documents — the Technical Interview Prompt, PRD, SD, and ADR — directly inside the app on a dedicated Deliverables page, fetched live from the `assignment/` folder rather than copy-pasted, so the reviewer never has to leave the running app to see the design artifacts that produced it. That is in addition to, not instead of, the curated app-specific documentation above.

I surface both through a dedicated documentation view inside the UI, backed by static Markdown rendered by the frontend. The important part is that the documentation is part of the product experience, not a separate uploaded file set.

### Documentation Hierarchy

I keep documentation in three layers so the reviewer can navigate it without guessing:

- **System docs:** the Technical Interview Prompt, PRD, SD, and ADR in `assignment/` — these are the required deliverables, and the app's Deliverables page renders them live from this folder.
- **Process docs:** delivery model and spec-driven implementation notes in `implementation/` — supporting reference material, not assignment deliverables.
- **Run docs:** README for prerequisites, commands, ports, test execution, reset steps, and walkthrough flow.
- **User docs:** app-owned help content inside the frontend for glossary, workflow guidance, endpoint summary, and safety notes.

The README links to `assignment/` and `implementation/` for anyone reading outside the app; the in-app Deliverables and Documentation views cover the same ground for anyone reviewing the running app.

---

## 15. Observability and Audit

### Logs

- request id
- trace id
- partner id
- endpoint
- model provider status
- tool invocation name and result status
- fallback activation reason

### Metrics

- anomaly resolution count
- mean time to resolution
- LLM success/failure rate
- fallback rate
- tool failure rate
- escalation rate
- severity distribution

### Traces

- endpoint request span
- LLM call span
- tool call spans
- persistence span
- UI action correlation id

### Audit Events

- who or what initiated resolution
- what input context was used
- which tools were called
- what side effects occurred
- whether human escalation was required

### Logging Pipeline

I route application logs through Serilog so structured events stay queryable and consistent across API, agent, and background worker components.

| Environment | Logging Path | Purpose |
| --- | --- | --- |
| local run | Serilog -> OpenSearch container | Fast search, correlation, and troubleshooting during development. |
| Lean Azure production path | Serilog -> OpenSearch-compatible sink or Azure-native observability stack | Preserve structured logs, correlation ids, and operational searchability in the target environment. |

The log shape should include request id, trace id, partner id, endpoint, tool name, provider status, fallback reason, and outcome status. The design should avoid logging secrets, raw payloads, or private model reasoning.

---

## 16. Security, Privacy, and Governance

I treat security as part of the runtime design, not as a later add-on.

### Security Model

- I run the assessment build with no authentication at all; every endpoint, including the admin/reset endpoints, is reachable without a login or session.
- I do not implement roles in the assessment build.
- I protect write operations with policy checks and keep side-effecting tool calls behind explicit approval rules.
- I minimize sensitive partner data in prompts and traces.
- I redact secrets, credentials, and raw payloads from logs.
- I store structured audit records for user actions, agent actions, and tool outcomes.
- I validate all inbound request payloads and all model outputs against typed schemas.
- I keep CORS and local network exposure conservative for the Local runtime; antiforgery tokens are not implemented since the assessment build has no session to protect.

### Production Authentication Path

The proper production path for this kind of app would be Microsoft Entra ID with OpenID Connect and OAuth 2.0, plus cookie-based auth for the web app and JWT bearer tokens for API calls. Authorization would then move to policy-based claims or role checks, and the app would enforce least privilege instead of a single local user.

### Agent Safety

- I separate read-only tools from side-effecting tools.
- I require policy checks before external outreach.
- I keep human review in the loop for critical partners and low-confidence decisions.
- I record concise reasoning summaries, not hidden chain-of-thought.
- I make fallback behavior deterministic so the system remains explainable when the model is unavailable.

### Security Delivery Artifacts

- authentication and authorization decisions;
- prompt-safety rules;
- tool-approval policy;
- audit log shape;
- secret-handling strategy;
- local threat notes for the Local runtime.

### SECURITY CAVEAT: The Entire API Is Unauthenticated

**⚠️ DEVELOPMENT-ONLY WARNING**

There is no login page, no session, and no authentication middleware anywhere in the assessment build — every endpoint on the API is reachable by anyone who can reach the port, not only the admin routes. That includes four unauthenticated admin endpoints in particular:

- `POST /admin/reset-data` — **truncates transactional data** (events, anomalies, traces, tool calls) and reseeds partners;
- `POST /admin/clear-data` — clears events, anomalies, and traces without reseeding;
- `POST /admin/generate-events` — **regenerates random test events**, cycling through 7 scenario types;
- `POST /admin/triage-all-events` — bulk-triages every pending event.

**None of these endpoints, nor any other endpoint in the API, must be exposed to production or shared environments as-is.**

Remediation for production:

1. Implement the authentication path described above (Entra ID / OIDC / OAuth 2.0, JWT bearer for the API, cookie session for the web app).
2. Restrict admin endpoints further by network policy (internal subnet only, VPN required) and an admin/test-only role.
3. Add an explicit environment variable gate that disables the admin endpoints in production.
4. Log all data reset operations with timestamps and correlation IDs.
5. Consider rate-limiting or cooldown periods between resets.
6. Move test data generation to a separate command-line tool or initialization script rather than a live endpoint.

**Local Development**: The endpoints are safe for CI/CD, isolated local testing, and assessment walkthroughs because the local environment has no external network exposure and no production data.

**Target State**: In a Kubernetes or Azure Container Apps production deployment, the whole API should sit behind the authentication path above, with admin routes additionally gated behind a separate admin service and strict network policy, or removed entirely if tests use a fixture loader rather than live reset.

---

## 17. Load Testing Strategy

I can load test the assessment implementation conceptually and locally. I test the target architecture at event-stream scale.

### API Load Tests

- Validate `/events/triage` with batch sizes of 1, 10, 100, and 1,000 events.
- Validate `/anomalies/resolve` under concurrent anomaly bursts.
- Measure p50, p95, and p99 latency.
- Test with LLM success, timeout, invalid response, and total provider outage.

### Event Pipeline Tests

- Simulate high-volume events from multiple source systems.
- Validate partitioning strategy by partner id or source system.
- Confirm backpressure behavior.
- Confirm idempotency and duplicate event handling.

### Agent-Specific Tests

- Ensure tool call limits prevent runaway loops.
- Ensure high-severity anomalies escalate.
- Ensure side-effecting tools are not called when policy forbids them.
- Ensure traces remain complete under partial tool failure.

---

## 18. Testing Strategy

### Unit Tests

- schema normalization
- severity scoring
- fallback classification
- remediation mapping
- tool registry behavior
- policy decisions

### Integration Tests

- event triage endpoint with synthetic inconsistent payloads
- anomaly resolution endpoint with mock tools
- LLM failure path
- invalid model output path
- high-severity escalation path

### Contract Tests

- request and response schema validation
- stable structured output for UI consumption

### Manual Walkthrough Tests

- Docker startup
- API docs load
- UI loads
- Walkthrough anomaly resolves
- trace displays correctly
- synthetic fixture reset produces stable synthetic data

---

## 19. Delivery Operating Model

I keep the detailed agentic SDLC, synthetic team roles, model selection, GitHub Project states, and review gates in [Agentic_Delivery_Operating_Model.md](../implementation/Agentic_Delivery_Operating_Model.md).

## 20. Initial GitHub Project Plan

I keep the milestone-level project plan in [Agentic_Delivery_Operating_Model.md](../implementation/Agentic_Delivery_Operating_Model.md) as well. The SD only needs to state that I plan the work through GitHub Project issues with explicit human review gates.

---

## 21. Architecture Decision Record

I keep the detailed tradeoffs and their rationale in [Architectural_Decision_Record.md](Architectural_Decision_Record.md). This design document stays focused on the system shape, runtime boundary, data flow, and final deliverables.

