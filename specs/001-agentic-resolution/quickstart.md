# Quickstart: Agentic Anomaly Resolution Platform

**Date**: 2026-07-08 | **Feature**: 001-agentic-resolution | **Audience**: Developers, QA, Operations

---

## Quick Summary

The Agentic Anomaly Resolution Platform automates the detection, triage, and resolution of B2B integration anomalies. This quickstart shows you how to:

1. Start the backend API (ASP.NET Core on port 5097)
2. Triage a raw integration event (classify + score)
3. Resolve a detected anomaly (orchestrate tools + reasoning)
4. Query resolution history (audit trail)

---

## Prerequisites

- **.NET 10 LTS SDK** installed (`dotnet --version` should show 10.0.x)
- **SQL Server 2019+** running locally (SQLEXPRESS) or via Docker
- **Clone the repository** and navigate to project root:
  ```bash
  cd c:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution
  ```

---

## Step 1: Start the Backend API

### Option A: Local .NET Runtime

```bash
cd src/TrueCommerce.Api
dotnet run
```

**Expected Output**:
```
info: Microsoft.Hosting.Lifetime[0]
      Now listening on: http://localhost:5097
```

### Option B: Docker Compose

```bash
# From repo root
docker-compose up -d
```

This starts:
- SQL Server container (SQLEXPRESS)
- API container (listening on http://localhost:5097)

### Step 2: Verify API is Healthy

```bash
curl http://localhost:5097/health

# Expected Response:
# {
#   "Status": "Healthy",
#   "Service": "TrueCommerce.Api"
# }
```

### Step 3: Open Swagger UI

Navigate to: **http://localhost:5097/swagger**

You should see API documentation for:
- System endpoints (/health, /system/logs)
- Operational endpoints (/operational/partners, /anomalies, /events, etc.)
- Tool endpoints (/tools/check-partner-health, /tools/check-sync-history, etc.)
- Triage & Resolution endpoints (/events/triage, /anomalies/resolve)

---

## Workflow 1: Triage a Raw Integration Event

### Scenario
You receive a raw event indicating a connector timeout from Walmart (a Tier1 partner). You need to classify it and get a severity score.

### Step 1: Get Partner ID

First, retrieve the list of partners to find Walmart's ID:

```bash
curl -X GET http://localhost:5097/operational/partners
```

**Response**:
```json
[
  {
    "Id": "p1p2p3p4-1234-5678-9abc-def012345678",
    "PartnerCode": "WALMART-001",
    "PartnerName": "Walmart Inc.",
    "PartnerTier": "Tier1",
    "SourceSystem": "EDI Gateway",
    "IsActive": true
  }
]
```

Copy `Id` for next step.

### Step 2: Triage the Event

```bash
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "CorrelationId": "sync-20260708-walmart-po-001",
    "SourceFormat": "EDI",
    "Events": [
      {
        "EventType": "sync_failed",
        "Timestamp": "2026-07-08T10:00:00Z",
        "Details": "EDI connector timeout: no response from EDICONNECT after 30 seconds"
      }
    ]
  }'
```

**Response** (200 OK):
```json
{
  "Id": "triage-001-uuid",
  "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
  "CorrelationId": "sync-20260708-walmart-po-001",
  "Classification": "ConnectorTimeout",
  "Severity": 6,
  "Confidence": 0.95,
  "ProviderName": "DeterministicRules",
  "ModelName": "rules-engine-v1",
  "CreatedAtUtc": "2026-07-08T10:00:01Z"
}
```

**What Happened**:
- Event was classified as "ConnectorTimeout" (deterministic rule matched)
- Severity is 6/10 (moderate; could escalate quickly if Tier1 partner)
- Confidence is 0.95 (high confidence in deterministic classification)

### Step 3: Check Triage History

```bash
curl -X GET "http://localhost:5097/operational/triage-history?partnerId=p1p2p3p4-1234-5678-9abc-def012345678&limit=10"
```

**Response** (200 OK):
```json
[
  {
    "Id": "triage-001-uuid",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "CorrelationId": "sync-20260708-walmart-po-001",
    "Classification": "ConnectorTimeout",
    "Severity": 6,
    "CreatedAtUtc": "2026-07-08T10:00:01Z"
  }
]
```

---

## Workflow 2: Resolve an Anomaly

### Scenario
An anomaly has been detected from the triage above. You now invoke the resolution agent to decide what action to take (investigate further, escalate, or auto-resolve).

### Step 1: Create Anomaly (if not auto-created by triage)

Typically, the system auto-creates an Anomaly record when triage produces Classification + Severity >= threshold. For manual testing, you can POST to /anomalies/create (or query existing anomalies first):

```bash
curl -X GET "http://localhost:5097/operational/anomalies?partnerId=p1p2p3p4-1234-5678-9abc-def012345678&status=Open"
```

**Response**:
```json
[
  {
    "Id": "anom-001-uuid",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "Title": "Connector timeout - Walmart EDI sync",
    "Status": "Open",
    "Severity": 6,
    "DetectedAtUtc": "2026-07-08T10:00:01Z"
  }
]
```

### Step 2: Resolve the Anomaly

```bash
curl -X POST http://localhost:5097/anomalies/resolve \
  -H "Content-Type: application/json" \
  -d '{
    "AnomalyId": "anom-001-uuid",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "TriageResult": {
      "CorrelationId": "sync-20260708-walmart-po-001",
      "Classification": "ConnectorTimeout",
      "Severity": 6
    },
    "BusinessContext": {
      "PartnerTier": "Tier1",
      "DocumentType": "PO",
      "ExpectedCadence": "Daily"
    }
  }'
```

**Response** (200 OK):
```json
{
  "TraceId": "trace-001-uuid",
  "FinalStatus": "Resolved",
  "ToolsInvoked": ["check_partner_health", "check_sync_history"],
  "ReasoningSummary": "Partner Walmart is operational (health_score=95). Sync history shows 90% success rate last 24 hours. Timeout is likely transient network issue. No escalation needed.",
  "EscalationFlag": false,
  "Confidence": 0.89,
  "ProviderName": "AzureFoundry",
  "ModelName": "gpt-54mini",
  "CompletedAtUtc": "2026-07-08T10:00:05Z"
}
```

**What Happened**:
1. Resolution agent was invoked with anomaly details
2. Agent selected 2 tools: check_partner_health + check_sync_history
3. Tools returned data showing partner is healthy and syncs are working
4. Agent reasoned: "This is a transient timeout, not a systemic issue"
5. Final status: "Resolved" (no further action needed)

### Step 3: View Resolution Audit Trail

```bash
curl -X GET "http://localhost:5097/operational/resolution-history?partnerId=p1p2p3p4-1234-5678-9abc-def012345678&limit=10"
```

**Response** (200 OK):
```json
[
  {
    "TraceId": "trace-001-uuid",
    "AnomalyId": "anom-001-uuid",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "FinalStatus": "Resolved",
    "ReasoningSummary": "Partner Walmart is operational...",
    "ToolsInvoked": ["check_partner_health", "check_sync_history"],
    "ProviderName": "AzureFoundry",
    "CompletedAtUtc": "2026-07-08T10:00:05Z"
  }
]
```

### Step 4: View Tool Invocation Details

```bash
curl -X GET "http://localhost:5097/operational/resolution/trace-001-uuid"
```

**Response** (200 OK, includes tool call records):
```json
{
  "TraceId": "trace-001-uuid",
  "AnomalyId": "anom-001-uuid",
  "FinalStatus": "Resolved",
  "ReasoningSummary": "...",
  "ToolCallRecords": [
    {
      "ToolName": "check_partner_health",
      "Status": "success",
      "RequestPayload": { "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678", "PartnerName": "Walmart Inc." },
      "ResponseData": { "is_active": true, "health_score": 95, "last_sync": "2026-07-08T10:00:00Z" },
      "Message": "Walmart is operational",
      "ExecutedAtUtc": "2026-07-08T10:00:02Z"
    },
    {
      "ToolName": "check_sync_history",
      "Status": "success",
      "RequestPayload": { "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678", "CorrelationId": "sync-20260708-walmart-po-001" },
      "ResponseData": { "success_rate": 0.9, "recent_events_count": 10, "last_sync": "2026-07-08T10:00:00Z" },
      "Message": "Sync history for Walmart Inc.: 90.00% success rate",
      "ExecutedAtUtc": "2026-07-08T10:00:03Z"
    }
  ]
}
```

---

## Workflow 3: Handle Escalation (High-Severity Issue)

### Scenario
A high-severity anomaly requires human intervention. The resolution agent escalates it to the operations team.

### Request

```bash
curl -X POST http://localhost:5097/anomalies/resolve \
  -H "Content-Type: application/json" \
  -d '{
    "AnomalyId": "anom-002-uuid",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "TriageResult": {
      "CorrelationId": "auth-20260708-walmart-001",
      "Classification": "AuthenticationFailure",
      "Severity": 9
    },
    "BusinessContext": {
      "PartnerTier": "Tier1",
      "DocumentType": "Invoice",
      "ExpectedCadence": "Daily"
    }
  }'
```

### Response (200 OK, escalated)

```json
{
  "TraceId": "trace-002-uuid",
  "FinalStatus": "Escalated",
  "ToolsInvoked": ["check_partner_health", "open_internal_ticket", "notify_partner_outreach"],
  "ReasoningSummary": "Partner credentials are invalid (auth check failed). High severity (Tier1, Invoice). Opened ticket INC-A1B2C3D4 and queued partner outreach notification. Credential refresh required.",
  "EscalationFlag": true,
  "Confidence": 0.92,
  "ProviderName": "AzureFoundry",
  "ModelName": "gpt-54mini",
  "CompletedAtUtc": "2026-07-08T10:05:10Z"
}
```

**What Happened**:
1. Agent detected AuthenticationFailure with severity 9 (critical for Tier1)
2. Agent invoked 3 tools: health check (failed), open ticket, notify partner
3. Final status: "Escalated" (human review required)
4. Internal ticket INC-A1B2C3D4 was opened
5. Partner outreach was queued

### View Escalated Anomalies

```bash
curl -X GET "http://localhost:5097/operational/anomalies?status=Escalated"
```

---

## Workflow 4: Monitor Real-Time Logs

The system streams structured logs in real-time via Server-Sent Events (SSE).

### Subscribe to Log Stream

```bash
curl -N http://localhost:5097/system/logs/stream
```

**Output** (continuous stream):
```
data: {"Timestamp":"2026-07-08T10:00:01Z","Level":"Information","Source":"POST /events/triage","Message":"Triage executed for correlation-id: sync-20260708-walmart-po-001"}
data: {"Timestamp":"2026-07-08T10:00:02Z","Level":"Information","Source":"POST /tools/check-partner-health","Message":"Tool invoked: PartnerId=p1p2p3p4"}
data: {"Timestamp":"2026-07-08T10:00:03Z","Level":"Information","Source":"POST /tools/check-sync-history","Message":"Sync history retrieved: 90% success rate"}
...
```

### Get Current Log Buffer

```bash
curl -X GET http://localhost:5097/system/logs
```

**Response** (200 OK):
```json
[
  {
    "Timestamp": "2026-07-08T10:00:01Z",
    "Level": "Information",
    "Source": "POST /events/triage",
    "Message": "Triage executed for correlation-id: sync-20260708-walmart-po-001"
  },
  {
    "Timestamp": "2026-07-08T10:00:02Z",
    "Level": "Information",
    "Source": "POST /tools/check-partner-health",
    "Message": "Tool invoked: PartnerId=p1p2p3p4"
  }
]
```

---

## Testing Scenarios

### Test 1: Triage Multiple Events in One Request

```bash
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "CorrelationId": "batch-20260708-001",
    "SourceFormat": "EDI",
    "Events": [
      {
        "EventType": "sync_failed",
        "Timestamp": "2026-07-08T10:00:00Z",
        "Details": "Connector timeout after 30 seconds"
      },
      {
        "EventType": "validation_error",
        "Timestamp": "2026-07-08T10:01:00Z",
        "Details": "PO missing ShipDate field"
      }
    ]
  }'
```

Expected: Both events classified independently with separate severity scores.

### Test 2: Invalid Partner ID (404)

```bash
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "00000000-0000-0000-0000-000000000000",
    "CorrelationId": "test-invalid-partner",
    "SourceFormat": "EDI",
    "Events": [{ "EventType": "sync_failed", "Timestamp": "2026-07-08T10:00:00Z", "Details": "Test" }]
  }'
```

Expected: Triage still returns 200 OK with classification, but tool health check will escalate.

### Test 3: LLM Timeout Fallback

Temporarily disable Azure OpenAI in appsettings.Development.json:
```json
{
  "Foundry": {
    "Endpoint": "",  // Empty = use deterministic fallback
    "Deployment": ""
  }
}
```

Restart API and re-run triage. Expected: ProviderName changes from "AzureFoundry" to "DeterministicRules".

---

## Common Commands Cheat Sheet

```bash
# Health check
curl http://localhost:5097/health

# List partners
curl http://localhost:5097/operational/partners

# List all open anomalies
curl "http://localhost:5097/operational/anomalies?status=Open"

# Triage event
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{ ... }'

# Resolve anomaly
curl -X POST http://localhost:5097/anomalies/resolve \
  -H "Content-Type: application/json" \
  -d '{ ... }'

# Get triage history for partner
curl "http://localhost:5097/operational/triage-history?partnerId=<PARTNER_ID>&limit=50"

# Get resolution trace with details
curl "http://localhost:5097/operational/resolution/<TRACE_ID>"

# Watch live logs
curl -N http://localhost:5097/system/logs/stream

# Get current log buffer
curl http://localhost:5097/system/logs

# Open Swagger UI
open http://localhost:5097/swagger
```

---

## Troubleshooting

### API Won't Start: "Could Not Connect to SQL Server"

**Fix**: Ensure SQL Server is running.
```bash
# For Docker Compose
docker-compose up -d sql-server
docker ps | grep sql

# For local SQLEXPRESS
sqlplus or SQL Server Management Studio
```

### Triage Returns "Service Unavailable" (503)

**Cause**: Database connection pool exhausted or migrations failed.

**Fix**: Check logs:
```bash
tail -f src/TrueCommerce.Api/bin/Debug/net10.0/logs/truecommerce-*.log
```

Or query logs via API:
```bash
curl http://localhost:5097/system/logs | jq '.[] | select(.Level == "Error")'
```

### Classification Always "UnclassifiedError"

**Cause**: Rule-based classifier may not have all event types in its rule set.

**Fix**: Check ErrorClassifier.cs and add new EventType → Classification mapping, or let LLM handle it (requires Azure OpenAI config).

---

## Next Steps

- **Production Deployment**: See Implementation/Docs/ for cloud deployment guide
- **Custom Tools**: Add new operational tools by implementing IOperationalTool interface
- **Performance Tuning**: Monitor /system/logs and database query times; add indexes as needed
- **Integration Testing**: Extend tests/TrueCommerce.Api.Tests/ with additional triage + resolution scenarios

