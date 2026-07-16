# TrueCommerce Assessment — Agentic Anomaly Resolution

This repository implements **Use Case Option 2 (Agentic Anomaly Resolution)** from the technical assessment: an autonomous system that detects failed partner data syncs and drives multi-step resolution through an agentic API endpoint, with a full resolution trace.

The build is intentionally **local-first**: everything runs on one machine, all agent actions (partner health check, sync history, ticketing, outreach, escalation) are **mocked tool implementations**, and the app is **container-ready** via the included Dockerfile and docker-compose. No cloud deployment is required to run or review it.

## Start Here

The assignment artifacts and design documents live in `docs/`:

- [Technical Interview Prompt](docs/Agentic_Technical_Interview_Prompt.md) — the original assessment prompt
- [PRD](docs/Agentic_Anomaly_Resolution_PRD.md) — discovery, requirements, and scope
- [Solution Design](docs/Agentic_Anomaly_Resolution_SD.md) — architecture diagrams, data flow, and load-testing strategy
- [ADR](docs/Architectural_Decision_Record.md) — tradeoffs and decisions
- [Delivery Model](docs/Agentic_Delivery_Operating_Model.md) — workflow and delivery control
- [Spec-Driven Implementation](docs/Agentic_Spec_Driven_Implementation.md) — spec-to-tasks handoff

## What the App Does

1. **Ingest / simulate**: synthetic partner events are generated in-code (`POST /admin/generate-events` creates a fixed batch of 10 events) or streamed continuously by the event broadcaster.
2. **Triage**: `POST /events/triage` classifies each event, assigns a severity score, and returns a structured remediation suggestion with provider metadata (model, prompt version, confidence, fallback reason).
3. **Resolve**: `POST /anomalies/resolve` runs the agentic resolution. The alert carries contextual metadata (partner tier, historical sync patterns, last known status) that feeds the agent's reasoning; a plan is produced, at least three operational tools are invoked (check partner health, check sync history, open internal ticket, notify partner outreach, escalate to operations), and a **resolution trace** (reasoning summary, tool call chain with real timings, escalation decision, confidence, prompt version) is persisted and returned.
4. **Audit**: every LLM interaction, tool invocation, and state change is written to an audit log and retrievable via the audit-trail endpoints.
5. **Observe**: the React dashboard shows events, anomalies, agent actions, resolution outcomes, and live system logs.

### AI Runtime and Graceful Degradation

The agent provider is selected at startup from the `Foundry` configuration section:

- **Default (this repo as checked out)**: deterministic rules-based provider — fully offline, repeatable, and honest about it (`ProviderName: "DeterministicRules"`).
- **Optional**: Azure AI Foundry (Azure OpenAI) provider with an LLM tool-calling loop. Enable it by supplying `Foundry__Endpoint`, `Foundry__Deployment`, and `Foundry__ApiKey` through environment variables or user-secrets. Any LLM failure falls back to the deterministic plan and reports the reason in `FallbackReason`.

**Never commit credentials.** Secrets belong in environment variables or `dotnet user-secrets`, not in this repository.

## Quick Start (Local)

Prerequisites: .NET 10 SDK, Node.js 20+, SQL Server Express (instance `SUBLIMENINJA\SQLEXPRESS01` or update the connection string in `src/TrueCommerce.Api/appsettings.Development.json`).

```bash
# Terminal 1: Start API (.NET 10)
cd src/TrueCommerce.Api
dotnet run
# Runs on http://localhost:5000 (Swagger at /swagger)

# Terminal 2: Start React UI (Vite)
cd src/TrueCommerce.Web
npm install && npm run dev
# Opens http://localhost:5173
```

Demo flow from the UI (or curl): **Generate Events → Triage All → open an anomaly → Resolve → inspect agent actions / audit trail**.

Detailed setup, troubleshooting, and verification steps: [Implementation/Docs/LOCAL_DEPLOYMENT.md](Implementation/Docs/LOCAL_DEPLOYMENT.md).

## Tests

```bash
dotnet test
```

The test project (`tests/TrueCommerce.Api.Tests`) is part of the solution and runs fully self-contained — integration tests use an in-process `WebApplicationFactory` with an in-memory database, so no live API or SQL Server is needed. Coverage spans unit tests (classification, scoring, tool orchestration, retry/resilience), integration tests (endpoints, workflows, concurrency, data consistency), and end-to-end pipeline tests (generate → triage → resolve → trace).

## Containerization

```bash
docker-compose up -d
# API:       http://localhost:5000
# Dashboard: http://localhost:3000
```

- `Dockerfile` — multi-stage .NET 10 build, non-root runtime user, health check
- `src/TrueCommerce.Web/Dockerfile` — Node build + static serve
- `docker-compose.yml` — API + UI containers; database stays on the host SQL Server; the containerized run uses the deterministic (mocked) agent path

## CI/CD

`.github/workflows/ci.yml` runs on every push and pull request:

1. **Build & Test** — restore, build, run the full test suite, publish test results and coverage artifacts
2. **Security Scanning** — vulnerable-package audit (`dotnet list package --vulnerable`)
3. **Code Quality** — API build with warnings treated as errors
4. **Publish Artifacts** — release publish of the API (container-ready output)

## Assignment Deliverables Map

| Deliverable | Where |
|---|---|
| Architecture diagram & strategy (incl. load testing) | [docs/Agentic_Anomaly_Resolution_SD.md](docs/Agentic_Anomaly_Resolution_SD.md) |
| Agentic API endpoint (alert in, ≥3 tools, resolution trace) | `POST /anomalies/resolve` in `src/TrueCommerce.Api` |
| Mock/synthetic data in code | `ResetDataService` + `/admin/generate-events` (fixed batch of 10) |
| Unit / integration tests | `tests/TrueCommerce.Api.Tests` |
| Dockerfile / containerization | `Dockerfile`, `docker-compose.yml` |
| CI pipeline (bonus) | `.github/workflows/ci.yml` |
| Tradeoff documentation (ADR) | [docs/Architectural_Decision_Record.md](docs/Architectural_Decision_Record.md) |
| Prompt versioning & graceful degradation | `Foundry` options (`PromptVersion`), persisted on every `ResolutionTrace`/`TriagedEvent`; provider fallback with recorded `FallbackReason` |

## Code and Commit Standards

- small, focused commits with clear messages
- typed contracts (DTOs) shared between layers
- structured logging (Serilog) plus a live in-app system log stream
- explicit error handling with graceful fallbacks on every AI path
- tests for core logic and failure paths
- documentation updated whenever behavior changes

## Repository

- Repository: <https://github.com/sublimeninjallc/TrueCommerce>
- Project board: <https://github.com/users/sublimeninjallc/projects/1>
