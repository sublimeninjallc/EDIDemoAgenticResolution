# Agentic Spec-Driven Implementation

## Purpose

I use this document to convert the assessment prompt into a spec-driven implementation plan that I can run from my local VS Code environment with GitHub Spec Kit.

This is the handoff layer between the approved design docs and the agentic implementation swarm. It tells the agents what to build, what to avoid, and how to work issue by issue.

I keep this document aligned with the interview prompt, the PRD, the SD, the ADR, and the delivery model. I do not use it to redesign the solution. I use it to operationalize the approved design.

## Tooling Goal

I use GitHub Spec Kit as the spec-driven development toolkit in my local VS Code environment.

My intent is:

- write the spec first;
- split the spec into plan and tasks;
- map tasks to GitHub issues;
- use the synthetic team only after the spec is stable;
- keep the human architect in control of scope and approval.

Spec Kit gives me a structured path from specification to implementation without turning the repo into a free-form prompt dump. I use it to keep the implementation predictable, traceable, and reviewable.

## Source Of Truth

The implementation team must treat these artifacts as authoritative:

1. `Assignment/Agentic_Technical_Interview_Prompt.md`
2. `Assignment/Agentic_Anomaly_Resolution_PRD.md`
3. `Assignment/Agentic_Anomaly_Resolution_SD.md`
4. `Assignment/Architectural_Decision_Record.md`
5. `Assignment/Agentic_Delivery_Operating_Model.md`
6. GitHub Project issues
7. This spec-driven implementation document

If a prompt, issue, or agent output conflicts with these artifacts, the artifact wins and the work stops until I resolve the conflict.

## Spec-Driven Flow

I run the work in this order:

1. **Read the original prompt**
   - extract the required deliverables;
   - identify the evaluation criteria;
   - identify constraints and assumptions.

2. **Write the spec**
   - define what the implementation must do;
   - define what it must not do;
   - define the success criteria;
   - define the fallback behavior.

3. **Break the spec into plan items**
   - separate architecture, database, API, tests, UI, Docker, CI, and docs;
   - keep each slice small enough to review quickly.

4. **Generate tasks**
   - map each plan item to a GitHub issue;
   - make the issue the unit of execution;
   - include acceptance criteria and validation steps.

5. **Execute with the swarm**
   - assign bounded work to the specialist agent best suited to it;
   - keep each agent inside its issue;
   - require human review before merge.

## Gap Analysis Rule

I do not let the team guess at missing requirements.

When the prompt is ambiguous, I convert the gap into one of these:

- an explicit assumption;
- a documented tradeoff in the ADR;
- a bounded issue with acceptance criteria;
- a non-goal in the SD or README.

I do not allow silent interpretation drift.

## Design Gap Analysis

I reviewed the interview prompt and the current design docs for missing or conflicting instructions. The remaining gaps are intentional implementation choices, not unresolved requirements.

### Resolved Design Gaps

- The prompt asks for event-driven thinking, but the assessment build does not need a real broker; I keep the design event-driven and the local implementation direct.
- The prompt mentions cloud data flow and Snowflake, but the assessment build can model that path architecturally and simulate the handoff locally.
- The prompt asks for AI integration and tool calling, but the local build can use mock or replaceable providers for deterministic behavior.
- The prompt requires CI/CD mindset, but the assessment build only needs visible GitHub Actions gating and an optional deploy step.
- The prompt requires a public repo and commit history, but the code can still stay local-first while I build it.

### Gap Analysis Refresh

I re-ran the gap analysis against the current PRD, SD, and ADR set. The remaining work is now implementation work, not design drift.

The only items still needing execution are:

- Azure AI Foundry project wiring and hosted model deployment;
- Foundry endpoint configuration and app authentication for the runtime AI provider;
- database schema implementation, naming, and seed data;
- Swagger/OpenAPI XML comments and endpoint examples;
- UI broadcaster and timer control;
- NSwag client-generation setup for the React app;
- GitHub Actions workflow with QA and security checks;
- mock alert surface for operational and security events;
- in-app documentation surface;
- GitHub issue creation from the frozen backlog;
- concrete API and UI project scaffolding.

I treat these as tracked backlog items. I do not treat them as design ambiguities anymore.

## Implementation Scope

The implementation must stay aligned with the approved assessment shape:

- one selected use case as the primary deliverable;
- the supporting use case only as needed to make the primary flow safe and explainable;
- local-first execution;
- event-driven design without brokered messaging in the assessment build;
- a frozen partner contract centered on Walmart and Amazon;
- deterministic synthetic data;
- simple local authentication model;
- Azure AI Foundry as the runtime AI provider;
- NSwag-generated typed API client for the React app;
- production-style logging, validation, and tests;
- GitHub Actions QA gate;
- documentation surfaced in the product and in the README.

## Frozen Contract

I treat the following as locked for the first implementation pass:

- API areas: `partners`, `events`, `anomalies`, `triage/resolution`, `logs`, `docs`
- Database name: `TrueCommerce`
- Authentication: simple hardcoded local login only
- UI shell: left navigation workspace with embedded docs and logs
- Mock data scope: 2 partners, a small event set, and a small anomaly set
- Partner names: `Walmart` and `Amazon`
- JSON contract casing: `PascalCase`
- Database approach: code-first EF Core with local SQL Server
- The first build will stay visible, reviewable, and local-first

These items are not open for re-design during issue slicing. I can still refine implementation details inside them, but I do not reopen the contract itself unless I explicitly change the spec.

## Swarm Handoff Model

The swarm executes only after the spec is stable and the work is split into GitHub issues.

I use a fan-out/fan-in model:

- I fan out a bounded issue to the right specialist;
- the specialist works only inside that issue;
- I fan in the result through human review;
- I only move forward after the review gate passes.

The swarm reads from GitHub issues, not from informal chat. That keeps the work auditable and prevents scope creep.

## Agent Roles

| Role | What It Handles | What It Must Not Do |
| --- | --- | --- |
| Principal Architect | Final scope, design approval, issue prioritization | Delegate final architectural decisions |
| Architecture Assistant | Spec wording, gap analysis, design reasoning | Invent new scope |
| Implementation Assistant | API code, service wiring, refactors | Merge or expand scope on its own |
| QA / Test Assistant | Test scenarios, edge cases, fallback validation | Approve its own output |
| Technical Writer | README, glossary, walkthrough, in-app docs | Rewrite architecture decisions |
| DevOps Assistant | Dockerfile, Compose, GitHub Actions | Add unmanaged cloud dependencies |
| Reviewer Assistant | Diff review, prompt compliance, risk notes | Override the human review gate |

## Local VS Code Workflow

I run the Spec Kit flow from my local VS Code environment.

That means:

- the spec artifacts live in the repo;
- the agent reads the spec from the working tree;
- the implementation is driven from GitHub issues and local files;
- I keep the workflow visible in the editor and in the repository history;
- I do not depend on a remote autonomous agent loop.

## Master Handoff Prompt

I use a master handoff prompt after the spec and issues are ready.

```text
You are working in the TrueCommerce assessment repository.

Source of truth:
- Assignment/Agentic_Technical_Interview_Prompt.md
- Assignment/Agentic_Anomaly_Resolution_PRD.md
- Assignment/Agentic_Anomaly_Resolution_SD.md
- Assignment/Architectural_Decision_Record.md
- Assignment/Agentic_Delivery_Operating_Model.md
- The GitHub issue assigned to you

Rules:
- Stay within the assigned issue scope.
- Do not introduce new frameworks or cloud dependencies without approval.
- Do not create autonomous side effects.
- Do not merge changes yourself.
- Keep changes small, typed, testable, and documented.
- Use the local VS Code / Spec Kit workflow as the implementation scaffold.
- Stop and report if the issue conflicts with the source docs.

Expected output:
- files changed
- tests added or updated
- validation steps
- any open risk or follow-up
```

## Acceptance Criteria For The Spec

The spec is complete when:

- the prompt requirements are mapped to explicit implementation slices;
- each slice has an issue or task;
- each issue has acceptance criteria;
- the swarm can execute without guessing;
- the human architect can review each result independently;
- the README, SD, ADR, and delivery doc still agree with the plan.

## Non-Negotiables

- No autonomous agent behavior.
- No hidden scope expansion.
- No brokered messaging in the assessment build.
- No role-based auth in the assessment build.
- No cloud dependency that blocks local execution.
- No local LLM provider in the assessment build.
- No implementation step without an issue and a review gate.

## Swarm Start Checklist

Before I hand work to the swarm, I make sure the following are true:

1. The prompt analysis is complete and the gaps are documented.
2. The PRD, SD, ADR, delivery model, and this document agree.
3. The first implementation slices are written as GitHub issues.
4. Each issue has scope, acceptance criteria, validation steps, and an owner.
5. The spec-kit plan is stable in my local VS Code workspace.
6. The GitHub Actions gate is defined before code changes start.
7. The operational controls, alerting plan, and broadcaster plan are reflected in the issue list.

## Initial Execution Order

I start the swarm with the smallest work that unlocks everything else:

1. Azure AI Foundry project, hosted agent/model deployment, and app connection settings;
2. repository scaffolding and solution structure;
3. database schema, EF Core mappings, and seed data;
4. API skeleton and shared contracts;
5. event triage endpoint and fallback logic;
6. agentic resolution endpoint and tool stubs;
7. UI dashboard and alert panels;
8. configurable synthetic broadcaster;
9. GitHub Actions QA and security gate;
10. documentation, Swagger polish, and walkthrough content.

This order keeps the first slices narrow and makes the operational flow observable early.

## Implementation Checklist

I keep the remaining work inside this document until each item becomes a GitHub issue:

- lock the final database table and column names;
- lock the DTO names for the API contracts (`EventsTriageRequest`, `EventsTriageResponse`, `AnomalyResolutionRequest`, `AnomalyResolutionResponse`, and read models);
- write the Swagger XML summary text for each endpoint;
- lock the Foundry config variable names for endpoint, deployment, and fallback mode;
- define the local login flow and the single-user access path;
- define the sample request and response payloads for triage, resolution, and read models;
- define the UI surfaces for trace, alerts, docs, and broadcaster control;
- convert the locked schema into the initial EF Core migration and seed plan;
- split the first GitHub issue set from the spec;
- run the swarm issue by issue with human review after each slice.

## Issue Slices

I break the first implementation pass into these GitHub issues:

| Issue | Scope | Acceptance Criteria |
| --- | --- | --- |
| 1. Solution scaffold | Create the .NET solution layout, React app wiring, shared config, and local run instructions. | The repo builds from a clean checkout, the API and web app start locally, and the README points to the correct commands. |
| 2. Database foundation | Add EF Core entities, `DbContext`, SQL Server connection setup, first migration, and deterministic seed data for `Walmart` and `Amazon`. | The database creates successfully, seeded rows appear, and the schema matches the frozen contract. |
| 3. Shared contracts | Define DTOs, request/response models, naming conventions, and OpenAPI summaries for the locked API surface. | The contract types are in one place, use `PascalCase`, and match the documented payload examples. |
| 4. Core API endpoints | Implement the partner, event, anomaly, triage, and resolution endpoints with logging and validation. | The endpoints respond locally, return typed data, and emit traceable logs. |
| 5. Agent provider wiring | Wire Azure AI Foundry behind the agent abstraction and define fallback behavior when the runtime provider is unavailable. | The app can call the agent provider through a stable interface and degrade cleanly when the provider is not reachable. |
| 6. React workspace | Build the left-nav workspace shell, overview panels, docs surface, and logs surface. | The UI renders the frozen sections, shows the operational summary, and keeps the layout consistent. |
| 7. Typed client generation | Add NSwag generation for the React client and wire the generated client into the UI. | The client is generated from the API contract and the web app consumes the generated types. |
| 8. Tests | Add unit and integration coverage for the contract, API behavior, EF Core persistence, and the main triage/resolution path. | The tests pass locally and cover the core logic plus at least one integration path instead of only trivial assertions. |
| 9. Docker and CI | Add the Dockerfile and a basic GitHub Actions workflow with visible validation gates. | The container image builds, the workflow runs on push, and the gate is documented. |
| 10. Documentation polish | Finalize README guidance, in-app docs content, glossary, and walkthrough notes. | The repository explains how to run, review, and understand the system without external guessing. |

Each issue stays intentionally small. I do not let one issue absorb an entire layer.

## Task Breakdown

Spec Kit still needs task-level steps under each issue. I use the issue as the backlog item and the task list as the execution plan.

| Issue | Typical Tasks |
| --- | --- |
| 1. Solution scaffold | Create solution and project files, wire local startup commands, add shared configuration, confirm build paths, add initial README run section. |
| 2. Database foundation | Define entities, configure `DbContext`, add connection string wiring, create migration, seed partners/events/anomalies, verify local database creation. |
| 3. Shared contracts | Define request/response DTOs, align naming, add XML comments and examples, validate OpenAPI output, keep contract types centralized. |
| 4. Core API endpoints | Implement controllers, add service layer calls, add validation, emit structured logs, return stable error shapes, verify endpoint behavior. |
| 5. Agent provider wiring | Define provider interface, add Foundry adapter, add fallback adapter, wire config values, verify runtime selection and degradation. |
| 6. React workspace | Build shell layout, navigation, overview panels, docs panel, logs panel, connect state to API responses, verify responsive behavior. |
| 7. Typed client generation | Configure NSwag, generate client from OpenAPI, wire generated client into React, validate build output, keep regeneration repeatable. |
| 8. Tests | Add unit tests for logic, add integration tests for API and EF Core, cover fallback paths, verify deterministic seed behavior. |
| 9. Docker and CI | Add Dockerfile, add compose or run guidance if needed, add GitHub Actions workflow, verify restore/build/test gate. |
| 10. Documentation polish | Finalize README, add glossary, add in-app docs, document local setup, document assumptions and operational notes. |

These tasks are the level the swarm should actually execute. The issue is the control point; the tasks are the work items inside it.

## Implementation Detail Locks

I still need these concrete details locked before implementation starts:

- Foundry configuration variable names, auth shape, timeout, retry, and fallback behavior
- exact triage and resolution output schemas
- deterministic fallback classifier rules
- tool method signatures and mock response fixtures
- agent planning and tool-selection rules
- exact seed records for partners, events, anomalies, and mock tool outputs
- locked error-category and partner-tier enumerations
- severity scoring algorithm and escalation thresholds
- broadcaster generation and replay logic
- trace structure and update order
- repository and project folder layout
- concrete request and response examples
- NSwag generation workflow and output path
- UI component and route structure
- test naming and fixture conventions
- local login shape and session handling
- logging configuration, enrichment, and redaction rules
- full environment variable list and defaults
- Docker Compose service layout, ports, and health checks
- prompt templates for triage and agent execution
- load-testing script choice, targets, and execution instructions
- AI status and fallback indicator rules
- pagination and rate-limiting policy
- exception handling and status code mapping
- retry behavior and backoff policy

I treat these as implementation contracts, not open design questions.

The canonical enum values, schemas, prompt contracts, and runtime policies live in the SD and ADR. This doc only lists the lock points that must remain stable while the swarm works.

## Current Coverage Audit

I checked the repo against the gap list and separated what is already present from what still needs to be built.

### Already Present

- API controller surface for partners, events, anomalies, triage, and resolution
- deterministic seed data for partners, events, anomalies, traces, and broadcaster settings
- left-nav React workspace shell with embedded docs and logs
- local JSON contract casing and structured dashboard data
- system log stream endpoint and in-memory log capture
- code-first EF Core schema and migration output
- deterministic triage and resolution services with classifier, scorer, provider abstraction, and tool registry
- expanded error-category contract with multiple operational failure modes

### Partially Present

- the runtime still uses the deterministic provider path; a Foundry-backed provider adapter is still needed for cloud execution
- local observability exists as a basic log stream, but Serilog/OpenSearch wiring is not yet formalized
- response tracing and metadata are present, but persistence of tool calls and traces still needs to be connected to the database layer

### Still Missing

- Azure AI Foundry provider adapter and credential wiring
- structured output validation schemas
- dedicated test project with unit and integration tests
- NSwag generation workflow
- Dockerfile and Docker Compose files
- GitHub Actions workflow
- explicit login/session implementation
- formal prompt templates
- load-testing assets
- persisted tool-call auditing and resolution-trace writes

I use this audit as the source of truth for the remaining work. Anything in the "Already Present" column stays out of the implementation backlog unless it needs refactoring.

## GitHub Issue Reset

I closed the provisional GitHub issues so the Spec Kit flow can regenerate the backlog from the initialized workspace instead of inheriting a manual pre-slice.

The next issue set will be generated after I run Spec Kit in the repo root and extract tasks from the frozen contract.

## Deliverable

This document exists so I can hand the approved spec to the synthetic team and have them execute it cleanly through GitHub issues in my local VS Code setup with Spec Kit.

