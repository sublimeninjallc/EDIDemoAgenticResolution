# Comprehensive Refactoring Plan: Interview-Ready POC

**Goal**: Make the agentic anomaly resolution POC crystal-clear, well-documented, and mistake-free for 1-hour architect interview

**Status**: ACTIVE - Follow this plan step-by-step

---

## Phase 1: Data Model & Database Reset

### Step 1.1: Clear Database

**Action**: Delete all data and reset schema to fresh state

```bash
# Stop API and frontend
pkill -f "dotnet run"
pkill -f "npm run dev"

# Connect to SQL Server and drop database
sqlcmd -S localhost\SQLEXPRESS -Q "DROP DATABASE IF EXISTS TrueCommerce"

# Restart API to recreate database from EF Core migrations
cd src/TrueCommerce.Api
dotnet run
# Wait for "Database migration succeeded" message
```

**Verification**: Open browser, confirm API returns empty anomalies list

---

### Step 1.2: Define Clear Data Model for Interview

**Action**: Create a clear, documented data model with realistic partner scenarios

**File to create**: `specs/001-agentic-resolution/docs/DATA_MODEL_INTERVIEW.md`

**Content Structure**:
```markdown
# Interview Data Model

## Partners (2 Clear Examples)

### Partner 1: Walmart (Tier1 - High Value)
- PartnerId: [UUID]
- PartnerName: "Walmart"
- PartnerTier: "Tier1"
- SourceSystem: "EDI Gateway A"
- Integration Format: "ANSI X12"
- Expected Sync: Daily inventory file (EDI 846) by 16:00 UTC
- Business Impact: "Missing daily sync blocks inventory replenishment"

### Partner 2: Amazon (Tier2 - Growing)
- PartnerId: [UUID]
- PartnerName: "Amazon"
- PartnerTier: "Tier2"
- SourceSystem: "API Connector"
- Integration Format: "REST JSON"
- Expected Sync: Real-time order events (push)
- Business Impact: "Delayed sync delays fulfillment"

## Anomalies (4 Clear Scenarios for Demo)

### Scenario 1: Walmart Missing Daily Sync (HIGH SEVERITY)
- Anomaly: "Walmart missing daily inventory file for 12+ hours"
- Partner: Walmart (Tier1)
- Type: "MissingExpectedSync"
- Severity: 9 (Tier1 penalty: +2)
- Status: "Open"
- Detected: 2 hours ago
- Expected Resolution: Check partner health → open ticket → escalate to human

### Scenario 2: Amazon Rate Limiting (MEDIUM SEVERITY)
- Anomaly: "Amazon API reporting rate limit on order events"
- Partner: Amazon (Tier2)
- Type: "RateLimitingError"
- Severity: 6 (Tier2, manageable)
- Status: "Open"
- Detected: 30 minutes ago
- Expected Resolution: Check sync history → adjust backoff → continue monitoring

### Scenario 3: Walmart Resolved Example (SHOW COMPLETION)
- Anomaly: "Walmart missing shipment acknowledgement"
- Partner: Walmart (Tier1)
- Type: "MissingAcknowledgement"
- Severity: 7 (was high, now resolved)
- Status: "Resolved"
- Resolved: 1 hour ago
- Show trace: Health check found issue → ticket opened → partner fixed → sync recovered

### Scenario 4: Amazon Deferred (SHOW ESCALATION)
- Anomaly: "Amazon authentication failure on API calls"
- Partner: Amazon (Tier2)
- Type: "AuthenticationFailure"
- Severity: 8 (high severity, but needs investigation)
- Status: "Escalated"
- Escalated: 15 minutes ago
- Show trace: Health check failed → couldn't auto-resolve → escalated to human

## Event Types (What Triggers Anomalies)

1. **SyncMissing**: Expected sync did not arrive (no data received)
2. **SyncDelayed**: Sync arrived late past SLA window
3. **SyncFailed**: Sync was attempted but failed (connection error, auth failure)
4. **AcknowledgementMissing**: Sent document, no confirmation received
5. **ValidationError**: Document failed schema validation
6. **ConnectorError**: Gateway/API connector reported error

## Tool Responses (What Agent Actions Return)

### Tool: check_partner_health
**Purpose**: Is the partner endpoint available and responding?
**Returns**:
- Status: "Healthy" | "Degraded" | "Down"
- LastCheckTime: timestamp
- HttpStatus: [200, 503, etc.]
- Message: Human-readable description

### Tool: check_sync_history
**Purpose**: What is the historical sync pattern for this partner?
**Returns**:
- LastSuccessfulSync: timestamp
- LastFailedSync: timestamp  
- SuccessRate: percentage (e.g., 98%)
- AverageLatencyMs: milliseconds
- RecentErrors: [list of recent error types]

### Tool: open_internal_ticket
**Purpose**: Create a support ticket for investigation
**Returns**:
- TicketId: "TC-1024"
- Status: "Created"
- AssignedTo: "Operations Team"
- Message: "Ticket created for Walmart inventory sync investigation"

### Tool: send_partner_outreach
**Purpose**: Send automated message to partner
**Returns**:
- OutreachId: UUID
- Status: "Sent" | "Failed"
- RecipientEmail: partner contact
- Message: "We detected missing sync, investigating..."

### Tool: escalate_to_human
**Purpose**: Notify operations team for immediate human review
**Returns**:
- EscalationId: UUID
- Status: "EscalatedToTeam"
- NotifiedUsers: [list of team members]
- Priority: "High" | "Critical"

## Severity Scoring Logic

**Base Score (by anomaly type)**:
- SyncMissing: 6
- SyncDelayed: 5
- SyncFailed: 7
- AcknowledgementMissing: 7
- ValidationError: 6
- ConnectorError: 8

**Tier Modifier**:
- Tier1: +2
- Tier2: +1
- Tier3: 0

**Age Modifier** (how long has this been happening):
- < 1 hour: +0
- 1-6 hours: +1
- 6-24 hours: +2
- 24+ hours: +3

**Final Severity**: MIN(10, Base + Tier + Age)

**Escalation Rules**:
- If severity >= 9 and tier = Tier1: AUTO-ESCALATE to human (no agent action)
- If severity >= 8 and tier = Tier1: Agent tries 1 tool, then escalate if inconclusive
- If severity >= 7 and tier = Tier2: Agent can take action, escalate if 2+ tools fail
- If severity < 7: Agent can try all tools, defer if no clear resolution
```

---

## Phase 2: Endpoint Naming & Documentation

### Step 2.1: Rename Endpoints for Clarity

**Current API Endpoints** → **Renamed Endpoints**:

| Old Name | New Name | Purpose |
|----------|----------|---------|
| `/events/triage` | `/api/v1/events/analyze` | Analyze raw events and classify them |
| `/anomalies/resolve` | `/api/v1/anomalies/resolve-agent` | Invoke agent to resolve anomaly |
| `/operational/anomalies` | `/api/v1/anomalies/list` | List active anomalies |
| `/operational/partners` | `/api/v1/partners/catalog` | List partner configuration |
| `/operational/events` | `/api/v1/events/recent` | Get recent operational events |
| `/operational/triage-history` | `/api/v1/events/analysis-history` | Get triage analysis results |
| `/operational/resolution-history` | `/api/v1/anomalies/resolution-history` | Get resolution traces |
| `/system/logs` | `/api/v1/system/logs` | Get system logs (keep as-is) |
| `/system/logs/stream` | `/api/v1/system/logs/stream` | Stream system logs (SSE, keep) |
| (NEW) | `/api/v1/anomalies/{id}/details` | Get full anomaly details + related events |
| (NEW) | `/api/v1/anomalies/{id}/trace` | Get resolution trace for anomaly |

**Action**: Create a new ControllerRename document mapping all changes

**File**: `specs/001-agentic-resolution/docs/ENDPOINT_REFERENCE.md`

---

### Step 2.2: Document Every Endpoint

**Action**: Create comprehensive endpoint documentation

**File to create**: `specs/001-agentic-resolution/docs/API_REFERENCE.md`

**Structure for each endpoint**:

```markdown
## Endpoint: POST /api/v1/events/analyze

**Purpose**: Analyze raw operational events and classify them into error categories

**When to use**: When you receive raw EDI messages, API errors, or file-processing failures

**Request Body**:
```json
{
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "CorrelationId": "SYNC-20260707-001",
  "SourceSystem": "EDI Gateway A",
  "SourceFormat": "ANSI_X12",
  "ObservedAtUtc": "2026-07-07T14:00:00Z",
  "Events": [
    {
      "EventType": "DocumentMissing",
      "RawPayload": "...",
      "Metadata": {}
    }
  ]
}
```

**Response (Success 200)**:
```json
{
  "CorrelationId": "SYNC-20260707-001",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "Classification": "MissingExpectedSync",
  "Severity": 9,
  "FallbackReason": null,
  "AnalysisStatus": "LLM Success",
  "Remediation": "Check partner health status and recent sync history",
  "Evidence": {
    "RawEventCount": 1,
    "SourceFormat": "ANSI_X12",
    "PartnerTier": "Tier1"
  }
}
```

**Response (Error 400)**:
```json
{
  "Error": "InvalidPartnerOrSource",
  "Message": "Partner ID not found in catalog",
  "RequestId": "req_123"
}
```

**Severity Levels**:
- 1-3: Low (monitoring, no immediate action)
- 4-6: Medium (schedule investigation)
- 7-8: High (take action, escalate if unresolved)
- 9-10: Critical (immediate escalation)

**Example Scenarios**:
1. Walmart missing daily sync → Severity 9 → Auto-escalate
2. Amazon rate limiting → Severity 5 → Monitor
3. Unknown partner → Error 400 → Fix upstream

---

## Endpoint: POST /api/v1/anomalies/resolve-agent

**Purpose**: Invoke the autonomous agent to resolve a specific anomaly

**When to use**: When you have an active anomaly and want the agent to investigate and take action

**Request Body**:
```json
{
  "AnomalyId": "anom-123",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "PartnerTier": "Tier1",
  "AnomalyType": "MissingExpectedSync",
  "Severity": 9,
  "Context": {
    "ExpectedSyncCadence": "Daily 16:00 UTC",
    "LastSuccessfulSync": "2026-07-06T16:00:00Z",
    "MissingSince": "12+ hours"
  }
}
```

**Response (Success 200)**:
```json
{
  "TraceId": "trace-456",
  "AnomalyId": "anom-123",
  "ResolutionStatus": "Escalated",
  "ToolsInvoked": [
    "check_partner_health",
    "check_sync_history",
    "escalate_to_human"
  ],
  "Actions": [
    {
      "Step": 1,
      "Tool": "check_partner_health",
      "Result": "Partner endpoint degraded",
      "Status": "Success"
    },
    {
      "Step": 2,
      "Tool": "check_sync_history",
      "Result": "Last sync 12 hours ago, success rate 98%",
      "Status": "Success"
    },
    {
      "Step": 3,
      "Tool": "escalate_to_human",
      "Result": "Escalated to Operations Team",
      "Status": "Success"
    }
  ],
  "ReasoningSummary": "Tier1 partner Walmart missing daily sync. Partner endpoint is degraded. Historical sync pattern is healthy. Escalated to operations team for investigation.",
  "Confidence": 0.95,
  "RequiresHumanReview": true,
  "Recommendation": "Contact Walmart technical team immediately"
}
```

**Agent Decision Logic**:
- If severity 9 + Tier1: Always escalate (no self-resolution)
- If severity 8 + Tier1: Try health check, escalate if negative
- If severity 6-7: Try tools, escalate if 2+ fail
- If severity < 6: Try all tools, defer if unclear

---

[Continue with remaining endpoints...]
```

---

## Phase 3: UI/UX Refactoring

### Step 3.1: Rename UI Buttons & Sections

**Action**: Update button labels to reflect domain language

**File**: `src/TrueCommerce.Web/src/App.tsx`

| Current | New | Why |
|---------|-----|-----|
| "Refresh Dashboard" | "Load Partner Events" | Shows what's happening |
| "Generate Messages" | "Analyze Events" | Domain term |
| "Run Orchestrate" | "Classify Event" | Clear action |
| "Run Resolve" | "Invoke Resolution Agent" | Shows agentic behavior |
| "Action Log" | "Resolution Trace" | Industry term |

---

### Step 3.2: Reorganize UI Layout

**Action**: Redesign dashboard with clear sections

**New Layout**:
```
┌─────────────────────────────────────────────────┐
│  AGENTIC ANOMALY RESOLUTION PLATFORM            │
├─────────────────────────────────────────────────┤
│                                                 │
│  ANOMALY QUEUE (Left Panel)          │  DETAILS │
│  ┌────────────────────────────────┐  │ (Right) │
│  │ Walmart - HIGH                 │  │         │
│  │ Missing Daily Sync (Tier1)     │  │ Partner │
│  │ Severity: 9 | Since: 12h       │  │ Details │
│  │ [RESOLVE] [DETAILS]            │  │         │
│  │                                │  │ Event   │
│  │ Amazon - MEDIUM                │  │ History │
│  │ Rate Limiting (Tier2)          │  │         │
│  │ Severity: 5 | Since: 30m       │  │ System  │
│  │ [RESOLVE] [DETAILS]            │  │ Logs    │
│  │                                │  │         │
│  └────────────────────────────────┘  │         │
│                                       │         │
│  RESOLUTION TRACE (Bottom)            │         │
│  ┌───────────────────────────────┐   │         │
│  │ Step 1: Checked partner       │   │         │
│  │ Step 2: Reviewed sync history │   │         │
│  │ Step 3: Escalated to human    │   │         │
│  └───────────────────────────────┘   │         │
│                                                 │
│  [Analyze Events] [Invoke Agent] [Refresh]    │
│                                                 │
│  DOCUMENTATION | SYSTEM LOGS | OPERATIONAL    │
│                                                 │
└─────────────────────────────────────────────────┘
```

---

## Phase 4: Logging Distinction (System vs Operational)

### Step 4.1: Define Log Types

**Action**: Create clear distinction in logging

**File to create**: `specs/001-agentic-resolution/docs/LOGGING_GUIDE.md`

```markdown
# Logging Guide: System Logs vs Operational Logs

## System Logs (Infrastructure)

**Purpose**: Track application health, errors, and technical events

**Examples**:
- "API started on port 5097"
- "Database migration completed successfully"
- "Connection pool reached max connections"
- "Exception: NullReferenceException in EventClassifier"
- "Serilog sink initialized for OpenSearch"

**Log Levels**:
- ERROR: Unhandled exceptions, critical failures
- WARN: Deprecated APIs, performance warnings
- INFO: Startup events, configuration loaded
- DEBUG: Detailed flow traces (dev only)

**When to show in UI**: Only errors, in a separate "System Health" section

---

## Operational Logs (Business Activities)

**Purpose**: Track anomaly resolution workflow, agent actions, business outcomes

**Examples**:
- "Analyzing event from Walmart (Tier1)"
- "Classified as: MissingExpectedSync | Severity: 9"
- "Tool invoked: check_partner_health → Status: Degraded"
- "Agent decision: Escalate to human (Tier1 critical)"
- "Resolution completed: Escalated | Confidence: 95%"

**Log Levels**:
- INFO: All business workflow steps
- WARN: Unexpected but recoverable conditions (fallback used)
- ERROR: Agent decision failed, escalation triggered

**Always show in UI**: Prominent in resolution trace timeline

---

## Log Message Format

### System Log Example
```
Timestamp: 2026-07-08 14:23:45.123
Level: ERROR
Source: EventClassifier
Message: Failed to parse ANSI X12 document
Exception: FormatException: Invalid segment separator
RequestId: req-5a92c1f3
```

### Operational Log Example
```
Timestamp: 2026-07-08 14:23:46.000
Level: INFO
Source: AnomalyResolver
Partner: Walmart (Tier1)
Anomaly: MissingExpectedSync
Message: Tool invoked: check_partner_health
Result: Endpoint Degraded
Status: Action taken by agent
RequestId: req-5a92c1f3
```

---

## UI Display Rules

**System Logs** → System Health Section (errors only)
```
🔴 SYSTEM HEALTH
Last API Error: "Database connection timeout" (5 min ago)
Last Build: Success (2h ago)
```

**Operational Logs** → Resolution Trace (all steps)
```
📋 RESOLUTION TRACE
[1] 14:23:46 Analyzed event from Walmart
[2] 14:23:47 Classified: MissingExpectedSync (Severity: 9)
[3] 14:23:48 Invoked: check_partner_health → Degraded
[4] 14:23:49 Invoked: escalate_to_human → Escalated
[5] 14:23:50 Resolution: Escalated to Operations
```

---

## Implementation in Code

**For System Logs** (add to `Program.cs` logging config):
```csharp
loggerConfig
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("logs/system-.log")
    .Enrich.FromLogContext()
```

**For Operational Logs** (custom EventLog table):
```csharp
public class OperationalEventLog
{
    public Guid Id { get; set; }
    public Guid CorrelationId { get; set; }
    public string PartnerName { get; set; }
    public string PartnerTier { get; set; }
    public string EventType { get; set; }  // "AnalyzedEvent", "InvokedTool", "ResolvedAnomaly"
    public string Message { get; set; }
    public string Result { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
```
```

---

## Phase 5: Implementation Execution

### Step 5.1: Update API Endpoints (Controllers)

**File**: `src/TrueCommerce.Api/Controllers/OperationalController.cs`

**Tasks**:
- [ ] Rename `/events/triage` → `/api/v1/events/analyze`
- [ ] Rename `/anomalies/resolve` → `/api/v1/anomalies/resolve-agent`
- [ ] Rename `/operational/anomalies` → `/api/v1/anomalies/list`
- [ ] Add `/api/v1/anomalies/{id}/details` endpoint
- [ ] Add `/api/v1/anomalies/{id}/trace` endpoint
- [ ] Update all Swagger XML comments

---

### Step 5.2: Update Frontend UI (React)

**File**: `src/TrueCommerce.Web/src/App.tsx`

**Tasks**:
- [ ] Rename button labels to domain language
- [ ] Reorganize layout (sidebar + details + trace)
- [ ] Add partner context as prominent section
- [ ] Distinguish system logs from operational logs
- [ ] Add "Severity" badge styling (critical/high/medium)

---

### Step 5.3: Seed Fresh Data

**File**: `src/TrueCommerce.Api/Infrastructure/SeedData.cs`

**Tasks**:
- [ ] Clear old seeding logic
- [ ] Add 2 partners (Walmart Tier1, Amazon Tier2)
- [ ] Add 4 anomalies (high/medium/resolved/escalated)
- [ ] Add realistic events for each anomaly
- [ ] Add tool response examples

---

### Step 5.4: Create Comprehensive Documentation

**Files to create**:
- [ ] `specs/001-agentic-resolution/docs/DATA_MODEL_INTERVIEW.md`
- [ ] `specs/001-agentic-resolution/docs/API_REFERENCE.md`
- [ ] `specs/001-agentic-resolution/docs/LOGGING_GUIDE.md`
- [ ] `specs/001-agentic-resolution/docs/ANOMALY_INTERPRETATION.md`
- [ ] `specs/001-agentic-resolution/docs/SCHEMA_DEFINITIONS.md`

---

## Phase 6: Verification & Testing

### Step 6.1: Verify Each Component

- [ ] API starts without errors
- [ ] All endpoints respond with correct status codes
- [ ] Database seeds with 4 anomalies
- [ ] Frontend loads and displays anomalies
- [ ] Partner context is visible on each anomaly card
- [ ] Resolution trace shows all steps
- [ ] Logs distinguish system vs operational

### Step 6.2: Test Complete Flow

- [ ] Load Partner Events → Events appear
- [ ] Analyze Events → Classification shows
- [ ] Invoke Resolution Agent → Trace shows tools + decisions
- [ ] LLM failure → Deterministic fallback works
- [ ] Tier1 critical → Auto-escalates

---

## Phase 7: Demo Preparation

### Step 7.1: Write Demo Script

**File to create**: `DEMO_SCRIPT_60MIN.md`

**Structure**:
```
Minute 0-5: Welcome + Architecture Overview
Minute 5-10: Business Context (Why this matters)
Minute 10-15: Show Dashboard + Anomalies
Minute 15-25: Live Demo: Analyze Event + Classify
Minute 25-40: Live Demo: Invoke Agent + Trace
Minute 40-50: Show Code + Tests + ADRs
Minute 50-60: Q&A + Production Path
```

---

## Success Criteria

- ✅ All 4 anomalies display with correct partner + tier + severity
- ✅ Each endpoint has complete documentation with examples
- ✅ UI buttons use domain language (not technical jargon)
- ✅ System logs ≠ Operational logs (clearly distinguished)
- ✅ Demo script is rehearsed and takes exactly 60 minutes
- ✅ Zero confusion about "what's a message" or "who owns this anomaly"
- ✅ Interviewer can trace one complete flow: Partner → Event → Triage → Agent → Trace

---

## Next Action

**Start with Phase 1: Data Model & Database Reset**
1. Run database cleanup script
2. Create DATA_MODEL_INTERVIEW.md
3. Run API to seed fresh data
4. Verify in browser

Once Phase 1 is complete, proceed to Phase 2.

