# Architectural Decision Records (ADRs)

**Agentic Anomaly Resolution Platform**  
**Last Updated:** 2026-07-10

---

## ADR-001: Provider Abstraction Over Direct LLM Calls

### Status: ✅ ACCEPTED

### Context
The platform needs LLM reasoning for triage classification and resolution planning. Direct LLM calls would couple business logic tightly to a specific provider (e.g., Azure OpenAI).

### Decision
Create an abstraction layer (`IResolutionAgentProvider` interface) with two implementations:
1. **AzureFoundryAgentProvider** — Production provider calling Azure AI Foundry
2. **DeterministicResolutionAgentProvider** — Fallback provider for testing/offline scenarios

### Rationale
- **Testability** — Deterministic provider eliminates network dependencies in unit tests; tests run fast, stable, repeatable
- **Resilience** — If Azure Foundry becomes unavailable, service falls back to rule-based reasoning instead of failing completely
- **Compliance** — Audit logs record which provider was used, why fallback occurred, model metadata (name, version)
- **Extensibility** — Easy to add new providers (local model, Claude API, competitor services) without changing business logic
- **Cost Control** — Fallback avoids unnecessary LLM API calls during CI/CD, testing, or emergency scenarios

### Consequences
**Positive:**
- Production-quality system still works when LLM provider is down
- Test suite is fast and deterministic (no network latency)
- Straightforward to migrate to different LLM provider
- Clear audit trail of provider selection and reasoning

**Negative:**
- Slight additional indirection (worth it for the benefits)
- Fallback provider logic must stay synchronized with actual LLM reasoning (mitigated by contracts)
- Two code paths to maintain (both tested, both documented)

### Alternatives Considered
1. **Direct LLM calls** — Simpler initially, but fragile, hard to test, fails completely if provider down
2. **Cached responses** — Reduces LLM calls, but stale in production, not suitable for dynamic anomalies
3. **Ensemble providers** — Run multiple providers, vote on outcome; too expensive, complex

### References
- `src/TrueCommerce.Api/Application/Agents/IResolutionAgentProvider.cs`
- `src/TrueCommerce.Api/Application/Agents/AzureFoundryAgentProvider.cs`
- `src/TrueCommerce.Api/Application/Agents/DeterministicResolutionAgentProvider.cs`

---

## ADR-002: Modular Monolith vs Microservices

### Status: ✅ ACCEPTED

### Context
The platform has three logical concerns: Event Triage, Anomaly Resolution, Tool Orchestration, Database, and UI. Should these be separate microservices or combined in one monolithic application?

### Decision
Build as a **modular monolith**: single ASP.NET Core application with clean internal boundaries and well-defined interfaces between modules. Preserve separation so the code can evolve toward services later.

### Rationale
- **Scope** — Assessment time constraint doesn't justify inter-service complexity (network, consistency, discovery, debugging)
- **Operability** — Single Docker image, single deployment pipeline, simpler local development
- **Clarity** — Focus stays on core functionality (LLM reasoning, tool orchestration, audit trails) not distributed systems
- **Evolvability** — Clean interfaces (`IEventsTriageService`, `IAnomalyResolutionService`, `IOperationalToolRegistry`) allow extraction to services without redesign
- **Testing** — End-to-end tests simpler with in-process service calls; integration tests don't cross network boundaries
- **Cost** — Fewer containers, simpler infrastructure, lower operational overhead

### Consequences
**Positive:**
- Fast iteration and debugging during assessment
- Clear separation of concerns via interfaces and dependency injection
- Easier to run locally and test
- Lower operational overhead (one app, one database, one deployment)

**Negative:**
- Single point of failure (mitigated: stateless services, load balancing at infrastructure level)
- Shared database (OK for now; if scale requires, extract specific services and maintain federated schema)
- All code in one repository (OK; could split to separate repos later if needed)
- Less horizontal scaling flexibility (mitigated: stateless design allows multiple instances behind load balancer)

### Future Migration Path
If anomaly resolution volume exceeds single-instance capacity:
1. Extract `AnomalyResolutionService` + tools into separate service with dedicated queue
2. Use Azure Service Bus for triage→resolution handoff
3. Maintain audit log federation via correlation IDs
4. API gateway routes `/anomalies/resolve` to resolution service

### Alternatives Considered
1. **Full microservices** — Triage service, Resolution service, Tool service, UI service, API Gateway
   - **Pros:** Horizontal scaling, independent deployment, language flexibility
   - **Cons:** Distributed transactions, network latency, service discovery, inter-service debugging, assessment complexity

2. **Layered monolith with module exports** — Single binary, but designed for extract-ability
   - **Pros:** Same as chosen, more explicit extract boundaries
   - **Cons:** Slightly more boilerplate, requires discipline

### References
- `src/TrueCommerce.Api/Application/Services/` — Clean service boundaries
- `src/TrueCommerce.Api/Application/Agents/` — Provider interface for swappability
- `src/TrueCommerce.Api/Application/Tools/` — Tool registry pattern
- `.github/workflows/ci.yml` — Single deployment pipeline

---

## ADR-003: Audit Trail in Separate Table vs Embedded in Domain Tables

### Status: ✅ ACCEPTED

### Context
Every LLM prompt, tool execution, and state change must be auditable for compliance. Should audit records be embedded in domain tables (e.g., `TriagedEvent.LlmPromptSent`) or stored in a separate `AuditLogs` table?

### Decision
Create a separate `AuditLogs` table capturing all 6 event types with complete payloads, independent from transactional domain state.

### Rationale
- **Compliance** — Audit trail immutable and separate from operational data; easier to validate for regulatory audits
- **Query Isolation** — Operational queries (list anomalies) don't need to load full audit payloads; separate tables optimize for use case
- **Scalability** — Audit grows unbounded; separate table allows archival/purging without affecting active operational data
- **Consistency** — Single source of truth for audit; domain tables reference audit via IDs, not duplicates
- **Reasoning Visibility** — 6 event types (Triage Classification, State Change, Tool Invocation, etc.) need different fields; one table can't cleanly represent all
- **Replay/Analysis** — Complete event stream storable for ML model training, forensics, compliance reporting

### 6 Event Types Captured
1. **TRIAGE_CLASSIFICATION** — Event classification decision (LLM prompt + response)
2. **TRIAGE_STATE_CHANGE** — Event state: Pending → Triaged
3. **ANOMALY_CREATED** — When severity triggers anomaly creation
4. **RESOLUTION_PLANNING** — Agent plan generation (LLM prompt + plan output)
5. **TOOL_INVOCATION** — Each tool execution (input + output + success/error)
6. **RESOLUTION_STATE_CHANGE** — Anomaly state: Open → Resolved/Escalated

### Consequences
**Positive:**
- Regulatory-ready audit trail (immutable, complete, retrievable)
- Operational queries fast (no join to large audit table)
- Historical analysis possible (train ML models on decision patterns)
- Forensics enabled (replay workflows, understand decisions)
- Compliance easier (one source for auditors to validate)

**Negative:**
- Additional table to manage and monitor
- Writes slightly slower (one extra insert per decision point)
- Storage cost (audit data grows over time; mitigated by retention policies)
- More complex queries if mixing operational + audit data

### Data Retention Policy
- **Operational tables** (anomalies, traces) — 30 days (soft), 90 days (hard)
- **Audit logs** — 7 years (regulatory requirement for financial/integration systems)
- **Archive strategy** — Move to Snowflake annually for long-term compliance storage

### Alternatives Considered
1. **Embedded in domain tables** — Add fields to Anomaly, TriagedEvent, ToolCallRecord
   - **Pros:** Simpler queries, fewer joins
   - **Cons:** Bloats operational tables, harder to archive, mixed concerns

2. **Event sourcing** — Store only events; reconstruct state
   - **Pros:** Complete history, event replay
   - **Cons:** Complex implementation, slower operational queries

### References
- `src/TrueCommerce.Api/Domain/Entities/AuditLog.cs`
- `src/TrueCommerce.Api/Application/Services/AuditLogService.cs`
- `src/TrueCommerce.Api/Controllers/OperationalController.cs` (audit query endpoints)

---

## ADR-004: Tool Registry Pattern

### Status: ✅ ACCEPTED

### Context
The platform needs to invoke 5+ operational tools (health check, sync history, notification, ticketing, escalation). How should tools be defined and discovered at runtime?

### Decision
Implement a registry pattern (`IOperationalToolRegistry`) where tools are registered at startup via dependency injection, and the agent requests tools by name at runtime.

### Rationale
- **Decoupling** — Agent reasoning doesn't hard-code tool names or dependencies; tools defined separately
- **Extensibility** — New tools can be added by registering them in `Program.cs`, no agent code changes
- **Testability** — Mock tool registry easy to inject in tests; can return predictable results
- **Configuration** — Tool availability, permissions, rate limits can be set at startup
- **Auditing** — Registry tracks which tools were available, which were invoked, success rates

### Tool Contract
Each tool implements `IOperationalTool`:
```csharp
public interface IOperationalTool
{
    string ToolName { get; }
    Task<OperationalToolResult> ExecuteAsync(OperationalToolContext context, CancellationToken cancellationToken);
}
```

### Tool Execution
Agent generates list of tool names; registry executes each:
```csharp
var plan = await agentProvider.CreatePlanAsync(toolContext); // Returns ["CheckPartnerHealthTool", "NotifyPartnerOutreachTool"]
foreach (var toolName in plan.ToolNames)
{
    var result = await toolRegistry.ExecuteAsync(toolName, toolContext, cancellationToken);
    // Result logged to audit trail
}
```

### Consequences
**Positive:**
- Clean separation between tool implementations and orchestration
- Easy to add new tools without changing agent code
- Tools can be versioned independently
- Rate limiting, auth, quotas managed at registry level
- Strong typing via `OperationalToolResult` contract

**Negative:**
- Tool names must match registry keys (mitigated: startup validation)
- If tool unavailable at runtime, fails gracefully (logged, traced)
- Registry complexity (mitigated: simple pattern, clear interfaces)

### Tool Management
**Adding a Tool:**
1. Create new class implementing `IOperationalTool`
2. Register in `Program.cs`: `builder.Services.AddScoped<IOperationalTool>(...)  `
3. Register in registry: `toolRegistry.Register(tool.ToolName, tool)`
4. Tests automatically validate tool availability

**Disabling a Tool:**
- Remove from registry without code changes (configuration-driven)

**Tool Policies:**
- Rate limit (calls/minute per partner)
- Timeout (max execution time)
- Retry (transient failure handling)
- Fallback (if tool fails, recommendation)

### Alternatives Considered
1. **Hard-coded tool invocation** — Agent directly calls tool classes
   - **Pros:** Simple initially
   - **Cons:** Tight coupling, hard to extend, not configurable

2. **Reflection-based discovery** — Scan assemblies for `IOperationalTool` implementations
   - **Pros:** No registration code
   - **Cons:** Slow startup, less explicit, harder to control ordering

### References
- `src/TrueCommerce.Api/Application/Tools/IOperationalToolRegistry.cs`
- `src/TrueCommerce.Api/Application/Tools/OperationalToolRegistry.cs`
- `src/TrueCommerce.Api/Application/Tools/CheckPartnerHealthTool.cs`
- `src/TrueCommerce.Api/Program.cs` (tool registration)

---

## ADR-005: Correlation IDs for Distributed Tracing

### Status: ✅ ACCEPTED

### Context
Events flow through multiple services (Triage → Anomaly Detection → Resolution). Debugging requires linking all events across the entire flow. How should this be tracked?

### Decision
Generate a `correlationId` (UUID) when an event enters the system; propagate it through all services, tools, and audit logs. Use it as the primary query key for audit trail retrieval.

### Rationale
- **Traceability** — All events for one flow linked by correlation ID
- **Debugging** — Support engineer can query: "What happened to partner X's sync on 2026-07-09?"
- **Compliance** — Complete audit trail for one anomaly retrievable in one query
- **Performance** — Index on `correlationId` enables fast retrieval of related events
- **Observability** — Logs can be filtered/aggregated by correlation ID

### Workflow Example
```
Client: POST /events/triage
  └─ Generate correlationId: "corr-12345-abcde"

EventsTriageService
  ├─ LlmInteractionAsync(..., correlationId)        → AuditLog (TRIAGE_CLASSIFICATION)
  ├─ StateChangeAsync(..., correlationId)           → AuditLog (TRIAGE_STATE_CHANGE)
  └─ StateChangeAsync(..., correlationId)           → AuditLog (ANOMALY_CREATED)

Later: POST /anomalies/resolve (same anomaly)
  └─ Reuse correlationId from TriagedEvent

AnomalyResolutionService
  ├─ LlmInteractionAsync(..., correlationId)        → AuditLog (RESOLUTION_PLANNING)
  ├─ Tool 1: LogToolInvocationAsync(..., correlationId) → AuditLog (TOOL_INVOCATION)
  ├─ Tool 2: LogToolInvocationAsync(..., correlationId) → AuditLog (TOOL_INVOCATION)
  └─ StateChangeAsync(..., correlationId)           → AuditLog (RESOLUTION_STATE_CHANGE)

Query: GET /operational/audit-trail?correlationId=corr-12345-abcde
  └─ Returns all 6 events in chronological order
```

### Consequences
**Positive:**
- Complete audit trail retrievable in one query
- Debugging and forensics simplified
- Regulatory compliance easier
- Performance optimization (indexed lookups)
- Supports machine learning analysis (full workflow context)

**Negative:**
- Adds parameter to every audit logging call (mitigated: standard pattern in all services)
- Database index overhead (negligible for typical workloads)
- Must propagate through async/await boundaries (mitigated: passed as service parameter)

### Propagation Rules
- Generated fresh for each triage request
- Reused through resolution workflow (same anomaly)
- Included in all HTTP responses for client tracking
- Included in all logs (structured logging context)
- Indexed for fast retrieval

### Query Endpoints
```
GET /operational/audit-trail?correlationId=corr-12345-abcde&limit=1000
GET /operational/audit-trail/anomaly/{anomalyId}
GET /operational/audit-trail/event/{triagedEventId}
```

### Alternatives Considered
1. **No correlation** — Query by anomaly ID or event ID separately
   - **Pros:** Simpler initially
   - **Cons:** Harder to trace workflow, multiple queries needed

2. **Request ID from HTTP header** — Use `X-Request-ID` if provided
   - **Pros:** Integrates with HTTP conventions
   - **Cons:** Optional, not all clients send it

### References
- `src/TrueCommerce.Api/Application/Services/AuditLogService.cs`
- `src/TrueCommerce.Api/Controllers/OperationalController.cs` (query endpoints)
- Database: `AuditLogs.CorrelationId` (indexed)

---

## ADR-006: Structured Logging with Serilog

### Status: ✅ ACCEPTED

### Context
The platform needs observability: operational logs, errors, audit trails, and performance metrics. How should logging be implemented?

### Decision
Use **Serilog** with structured logging (key-value pairs, not strings), enabling queryable logs with correlation IDs, scoped context, and configurable sinks (console in dev, EventSource for UI).

### Rationale
- **Queryability** — Parse logs as JSON; filter by level, timestamp, correlation ID
- **Context Propagation** — Correlation ID automatically included in all logs (via LogContext)
- **Sink Flexibility** — Same configuration supports console (dev), EventSource (UI streaming), Seq (observability), Azure AppInsights (production)
- **Performance** — Structured properties enable fast filtering without regex parsing
- **Compliance** — Audit events logged with full context for regulatory audits

### Log Levels
```
Information  — Normal operation (requests, operations completed)
Warning      — Anomalies, degradation, fallback triggered
Error        — Failures, exceptions, tool failures
Critical     — System-level failures requiring immediate action
```

### Structured Logging Example
```csharp
// Bad: string-based
logger.LogInformation("Triaged event " + eventId + " with severity " + severity);

// Good: structured
logger.LogInformation("Event triaged: {EventId} with severity {Severity}", eventId, severity);

// Queryable in logs: filter by Severity=4, or find all events for EventId=...
```

### Correlation ID Context
```csharp
using (LogContext.PushProperty("CorrelationId", correlationId))
{
    logger.LogInformation("Processing started");
    // All logs within this scope automatically include CorrelationId
}
```

### Consequences
**Positive:**
- Operational visibility (what went wrong, when, for whom)
- Debugging faster (find related logs via correlation ID)
- Compliance documentation (structured, queryable audit)
- Performance tracking (timing of operations)
- Extensible (add new sinks as observability needs grow)

**Negative:**
- Slightly more verbose at call sites (worth it)
- Requires Serilog configuration understanding
- Log volume grows (mitigated: retention policies, compression)

### Sink Configuration
```json
{
  "Serilog": {
    "MinimumLevel": "Information",
    "WriteTo": [
      { "Name": "Console" },
      { "Name": "Seq", "Args": { "serverUrl": "http://seq:5341" } }
    ]
  }
}
```

### Log Retention
- **Console/EventSource** — Last 1000 entries
- **Seq/AppInsights** — 30 days hot, 90 days warm, 7 years archived

### Alternatives Considered
1. **NLog** — Similar capabilities, more XML configuration
   - **Pros:** Mature, good documentation
   - **Cons:** Less JSON-friendly

2. **Trace/Debug** — Built-in .NET logging
   - **Pros:** No dependencies
   - **Cons:** Limited structure, hard to query

### References
- `src/TrueCommerce.Api/Infrastructure/Logging/` — Logging configuration
- `src/TrueCommerce.Api/Infrastructure/Logging/SystemLogStream.cs` — EventSource for real-time UI
- `appsettings.json` — Serilog configuration

---

## ADR-007: Entity Framework Core Code-First Migrations

### Status: ✅ ACCEPTED

### Context
Database schema must evolve with code (new audit fields, new tables, etc.). Should migrations be manual SQL or generated from code?

### Decision
Use **EF Core code-first migrations**: define C# classes (entities), generate migrations automatically, apply at startup.

### Rationale
- **Version Control** — Schema changes tracked in git alongside code
- **Consistency** — Entity definitions and database schema in sync
- **Safety** — Migrations reversible, testable before production
- **Clarity** — Single source of truth (entity classes), no duplicate definitions
- **Automation** — CI/CD can auto-apply migrations on deployment

### Migration Workflow
```bash
# Add new entity or modify existing
dotnet ef migrations add AddAuditLogTable

# Creates: Migrations/[timestamp]_AddAuditLogTable.cs
# Contains: Up() and Down() methods

# Apply migrations
dotnet ef database update

# Production: applied at startup via Database.Migrate()
```

### Consequences
**Positive:**
- Schema changes visible in git history
- Easy to understand what changed when
- Migrations reversible for debugging
- Automatic at application startup (no manual steps)
- Testable (each migration validated)

**Negative:**
- EF Core limitations (some complex schemas hard to express)
- Migration script not human-readable SQL (mitigated: can be inspected)
- Database-first approaches not supported (OK for this project)

### Idempotent Migrations
All migrations are idempotent (safe to run multiple times):
```csharp
migrationBuilder.CreateTable("AuditLogs", 
    t => {
        // If table exists, no error
        if (!migrationBuilder.ActiveProvider.Contains("SqlServer"))
            return;
        
        // Migration logic
    }
);
```

### Testing Migrations
Each test gets a unique test database:
```csharp
var connection = new SqliteConnection("DataSource=:memory:");
var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
    .UseSqlite(connection)
    .Options;

using var context = new TrueCommerceDbContext(options);
context.Database.Migrate(); // Apply all migrations
```

### Alternatives Considered
1. **Database-first** — Create schema in database, generate entities
   - **Pros:** DBA can design independently
   - **Cons:** Harder to version, schema drifts from code

2. **Manual SQL migrations** — Write raw SQL scripts
   - **Pros:** Full control
   - **Cons:** Hard to version, error-prone, manual testing

### References
- `src/TrueCommerce.Api/Infrastructure/Migrations/` — All migrations
- `src/TrueCommerce.Api/Infrastructure/TrueCommerceDbContext.cs` — Entity definitions
- `src/TrueCommerce.Api/Program.cs` — Automatic migration on startup

---

## ADR-008: Fallback to Deterministic Provider on LLM Failure

### Status: ✅ ACCEPTED

### Context
Azure AI Foundry may be unreachable (network, rate limit, quota, service down). Should the service fail, use cached results, or use fallback logic?

### Decision
Implement graceful fallback to `DeterministicResolutionAgentProvider` when `AzureFoundryAgentProvider` fails. Log the fallback reason in audit trail.

### Rationale
- **Resilience** — Service continues operating instead of failing
- **User Experience** — Users don't see errors; instead get deterministic (but valid) resolution plan
- **Observability** — Audit log shows when/why fallback was used
- **Cost** — Avoids unnecessary LLM API calls if provider is down
- **SLA** — Service availability improves (no hard dependency on external provider)

### Fallback Trigger Points
```csharp
try
{
    plan = await azureFoundryProvider.CreatePlanAsync(context);
}
catch (HttpRequestException ex)  // Network timeout, connection refused
{
    logger.LogWarning("Azure Foundry unreachable: {Exception}. Using fallback.", ex);
    plan = await deterministicProvider.CreatePlanAsync(context);
    plan.ProviderMetadata.FallbackReason = "Azure unavailable";
}
catch (OperationCanceledException ex)  // Timeout
{
    logger.LogWarning("Azure Foundry timeout: {Exception}. Using fallback.", ex);
    plan = await deterministicProvider.CreatePlanAsync(context);
    plan.ProviderMetadata.FallbackReason = "Azure timeout";
}
```

### Fallback Behavior
Deterministic provider uses rule-based logic:
- If severity ≤ 2: No action
- If severity 3-4: Notify partner
- If severity 5: Notify + ticket + escalate
- Confidence always 0.5 (uncertainty)

### Audit Trail Recording
```json
{
  "eventType": "RESOLUTION_PLANNING",
  "llmPrompt": "{...}",
  "llmResponse": "{...}",
  "providerMetadata": {
    "providerName": "Deterministic",
    "fallbackReason": "Azure Foundry timeout (exceeded 30s)"
  },
  "confidence": 0.50
}
```

### Consequences
**Positive:**
- Service availability no longer hard-dependent on LLM provider
- Graceful degradation (works, just less intelligent)
- Audit trail transparent about fallback usage
- Reasonable fallback behavior (rules still valid)

**Negative:**
- Fallback decisions less nuanced than LLM (acceptable; rules are proven)
- Two code paths to maintain (both tested, both simple)
- May mask problems if fallback succeeds (mitigated: audit logging alerts)

### Monitoring Fallback Events
```sql
SELECT COUNT(*) as FallbackCount, FallbackReason
FROM AuditLogs
WHERE EventType = 'RESOLUTION_PLANNING'
  AND JSON_VALUE(providerMetadata, '$.fallbackReason') IS NOT NULL
GROUP BY FallbackReason
```

This tells you if LLM provider is frequently unavailable.

### Recovery from Fallback
Once Azure Foundry recovers:
1. Next triage request uses Azure Foundry normally
2. No restart needed
3. Audit trail shows provider switched back

### Alternatives Considered
1. **Fail-fast** — Return error if LLM unavailable
   - **Pros:** Explicit about limitation
   - **Cons:** Poor user experience, support load

2. **Cache previous responses** — Use cached LLM output
   - **Pros:** Reduces LLM calls
   - **Cons:** Stale decisions, not suitable for dynamic anomalies

### References
- `src/TrueCommerce.Api/Application/Agents/AzureFoundryAgentProvider.cs` (try-catch)
- `src/TrueCommerce.Api/Application/Agents/DeterministicResolutionAgentProvider.cs` (fallback logic)
- Tests validating fallback behavior

---

## Summary of Decisions

| ADR | Decision | Rationale | Status |
|---|---|---|---|
| ADR-001 | Provider abstraction | Testability + resilience + compliance | ✅ Accepted |
| ADR-002 | Modular monolith | Assessment scope + clarity + evolvability | ✅ Accepted |
| ADR-003 | Separate audit table | Compliance + query isolation + scalability | ✅ Accepted |
| ADR-004 | Tool registry pattern | Decoupling + extensibility + auditability | ✅ Accepted |
| ADR-005 | Correlation IDs | Traceability + debugging + compliance | ✅ Accepted |
| ADR-006 | Structured logging | Queryability + context + performance | ✅ Accepted |
| ADR-007 | EF Core migrations | Version control + consistency + safety | ✅ Accepted |
| ADR-008 | Fallback provider | Resilience + UX + observability | ✅ Accepted |

---

## Future Considerations

### Potential ADRs (Out of Scope for Assessment)

**ADR-009: Service Extraction Path**
- Extract Resolution Service if scale requires horizontal scaling
- Use Azure Service Bus for triage→resolution queue
- Maintain federation via correlation IDs

**ADR-010: Analytics Sink**
- Stream canonical events to Snowflake for reporting
- Snowpipe for real-time ingestion
- Schema: partner, document type, severity, resolution outcome

**ADR-011: Partner-Specific Policies**
- Configuration table per partner (retry limits, SLA, escalation threshold)
- Override system defaults for high-value partners
- Update via admin UI or API

**ADR-012: Multi-Provider Orchestration**
- Call multiple LLM providers; consensus voting on decisions
- Improves confidence for complex anomalies
- Higher cost but better reliability

---

**Last Reviewed:** 2026-07-10  
**Next Review:** As architecture evolves or new significant decisions are made

