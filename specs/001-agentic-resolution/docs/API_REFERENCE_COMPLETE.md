# Complete API Reference: Agentic Anomaly Resolution Platform

**Last Updated**: 2026-07-08  
**Version**: 1.0  
**Base URL**: `http://localhost:5097/api/v1`

---

## Overview

The API provides three main workflows:

1. **Event Analysis** (`POST /events/analyze`) - Classify raw operational events
2. **Anomaly Resolution** (`POST /anomalies/resolve-agent`) - Invoke agent to resolve anomalies
3. **Dashboard Queries** (GET endpoints) - Fetch data for UI display

---

## Authentication

**Current**: Simple local authentication (single user)  
**Production Path**: Microsoft Entra ID + OAuth 2.0  

No auth header required for local assessment.

---

## Error Response Format

All errors follow this standard format:

```json
{
  "Error": "ErrorCode",
  "Message": "Human-readable error description",
  "RequestId": "req-123abc",
  "Details": {
    "Field": "What went wrong",
    "Timestamp": "2026-07-08T14:45:00Z"
  }
}
```

**Common HTTP Status Codes**:
- `200 OK` - Request succeeded
- `400 Bad Request` - Invalid input (missing partner, bad format)
- `404 Not Found` - Resource not found (anomaly ID doesn't exist)
- `500 Internal Server Error` - Server error (LLM timeout, database error)
- `503 Service Unavailable` - AI provider unreachable

---

---

## ENDPOINT 1: Event Analysis

### POST /api/v1/events/analyze

**Purpose**: Analyze raw operational events and classify them into error categories

**Use Case**: When you receive raw EDI documents, API errors, sync failures, or file-processing failures

**Business Outcome**: Returns normalized classification, severity score, and remediation suggestions

---

### Request Body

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
      "ExternalReference": "PO-10492",
      "RawPayload": "ISA*00*...[actual X12 EDI data]...",
      "Metadata": {
        "DocumentType": "846",
        "PartnerControlNumber": "000001234",
        "ExpectedBy": "16:00 UTC"
      }
    }
  ]
}
```

**Field Definitions**:

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `PartnerId` | UUID | Yes | Partner's system ID (e.g., Walmart or Amazon) |
| `CorrelationId` | String | Yes | Unique identifier for this event batch (for tracking) |
| `SourceSystem` | String | Yes | Where the event originated (e.g., "EDI Gateway A", "API Connector B") |
| `SourceFormat` | String | Yes | Data format ("ANSI_X12", "EDIFACT", "REST_JSON", "SFTP_CSV") |
| `ObservedAtUtc` | DateTime | Yes | When event was detected (ISO 8601 UTC) |
| `Events` | Array | Yes | Array of one or more raw events to analyze |
| `Events[].EventType` | String | Yes | Type of event ("DocumentMissing", "SyncFailed", "ValidationError", etc.) |
| `Events[].RawPayload` | String | Yes | Raw data (EDI segment, JSON, error message) |
| `Events[].Metadata` | Object | No | Optional context (control numbers, timestamps, partner-specific data) |

---

### Response (Success 200)

```json
{
  "CorrelationId": "SYNC-20260707-001",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "PartnerTier": "Tier1",
  "Classification": "MissingExpectedSync",
  "Severity": 9,
  "FallbackReason": null,
  "AnalysisStatus": "LLM Success",
  "Remediation": "Check partner health status and recent sync history immediately. Tier1 partner missing critical daily sync.",
  "Evidence": {
    "RawEventCount": 1,
    "SourceFormat": "ANSI_X12",
    "PartnerTier": "Tier1",
    "TimeToAnalyzeMs": 245
  },
  "ModelMetadata": {
    "ModelName": "gpt-5.4-mini",
    "ModelVersion": "2026-03-17",
    "PromptVersion": "1.0",
    "LLMProvider": "Azure AI Foundry"
  },
  "RequestId": "req-5a92c1f3"
}
```

**Response Field Definitions**:

| Field | Type | Description |
|-------|------|-------------|
| `Classification` | String | Error category (MissingExpectedSync, SyncDelayed, ValidationError, etc.) |
| `Severity` | Integer | 1-10 score (1=low, 10=critical) |
| `FallbackReason` | String or null | If null: LLM used. If string: Reason why deterministic fallback was used instead |
| `AnalysisStatus` | String | "LLM Success", "Fallback Used", "Error" |
| `Remediation` | String | Suggested next steps for human operator |
| `ModelMetadata` | Object | Versioning info for this analysis (for audit trail) |

---

### Classification Categories (Possible Values)

```
MissingExpectedSync
  → Expected sync did not arrive by SLA time
  → Severity base: 6 + tier modifier + age modifier
  → Example: Walmart daily 846 file missing 12+ hours

SyncDelayed
  → Sync arrived but late (past SLA window)
  → Severity base: 5
  → Example: Amazon order events arriving 2+ hours late

SyncFailed
  → Sync was attempted but failed
  → Severity base: 7
  → Example: EDI gateway reports connection refused

MissingAcknowledgement
  → Sent document but no confirmation received
  → Severity base: 7
  → Example: Sent EDI 850 (PO) but no EDI 997 (ack) received

ValidationError
  → Document failed schema or syntax validation
  → Severity base: 6
  → Example: XML document has malformed elements

AuthenticationFailure
  → API or gateway authentication failed
  → Severity base: 8
  → Example: OAuth token expired, 401 Unauthorized

RateLimitingError
  → Partner API returning rate limit (429)
  → Severity base: 4
  → Example: Amazon API: "Too Many Requests"

ConnectorError
  → Integration connector (EDI gateway, API bridge) reported error
  → Severity base: 8
  → Example: "EDI Gateway timeout after 30 seconds"

Unknown
  → Could not classify with confidence
  → Severity base: 4
  → Recommendation: Escalate for human review
```

---

### Response (Error 400 - Invalid Partner)

```json
{
  "Error": "InvalidPartner",
  "Message": "PartnerId '00000000-0000-0000-0000-000000000000' not found in partner catalog",
  "RequestId": "req-5a92c1f3"
}
```

---

### Response (Error 500 - LLM Failure → Fallback Used)

```json
{
  "CorrelationId": "SYNC-20260707-001",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "PartnerTier": "Tier1",
  "Classification": "MissingExpectedSync",
  "Severity": 8,
  "FallbackReason": "LLM timeout after 10 seconds",
  "AnalysisStatus": "Fallback Used",
  "Remediation": "Deterministic fallback: Check partner health and recent sync patterns.",
  "Evidence": {
    "FallbackActivatedAt": "2026-07-08T14:45:00Z",
    "LLMAttemptMs": 10000,
    "SourceFormat": "ANSI_X12"
  },
  "ModelMetadata": {
    "ModelName": "Deterministic Fallback Classifier",
    "PromptVersion": "fallback_v1",
    "LLMProvider": "None (rule-based)"
  },
  "RequestId": "req-5a92c1f3",
  "Message": "LLM provider unavailable, using deterministic classifier"
}
```

**Note**: When `FallbackReason` is populated, the system gracefully degraded. Results are still valid for anomaly resolution.

---

---

## ENDPOINT 2: Anomaly Resolution Agent

### POST /api/v1/anomalies/resolve-agent

**Purpose**: Invoke the autonomous agent to investigate and resolve an anomaly

**Use Case**: When you have an active anomaly and want the agent to take action (check health, open tickets, escalate)

**Business Outcome**: Returns resolution trace showing all tools invoked, results, and final decision

---

### Request Body

```json
{
  "AnomalyId": "anom-0001-0000-0000-000000000001",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "PartnerTier": "Tier1",
  "AnomalyType": "MissingExpectedSync",
  "Severity": 9,
  "Context": {
    "ExpectedSyncCadence": "Daily 16:00 UTC",
    "LastSuccessfulSync": "2026-07-06T16:00:00Z",
    "MissingSince": "12+ hours",
    "SourceSystem": "EDI Gateway A",
    "SourceFormat": "ANSI_X12",
    "IntegrationFormat": "EDI 846 Inventory Advice"
  }
}
```

**Field Definitions**:

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `AnomalyId` | UUID | Yes | Unique anomaly identifier |
| `PartnerId` | UUID | Yes | Which partner this anomaly belongs to |
| `PartnerName` | String | Yes | Human-readable partner name |
| `PartnerTier` | String | Yes | Partner priority tier (Tier1, Tier2, Tier3) |
| `AnomalyType` | String | Yes | Anomaly classification (from previous analysis) |
| `Severity` | Integer | Yes | 1-10 severity score |
| `Context` | Object | Yes | Business context for agent reasoning |
| `Context.ExpectedSyncCadence` | String | Yes | When partner sync should occur |
| `Context.LastSuccessfulSync` | DateTime | Yes | Last time sync worked |
| `Context.MissingSince` | String | Yes | How long anomaly has existed |

---

### Response (Success 200 - Escalated)

```json
{
  "TraceId": "trace-456",
  "AnomalyId": "anom-0001-0000-0000-000000000001",
  "ResolutionStatus": "Escalated",
  "ToolsInvoked": [
    "check_partner_health",
    "escalate_to_human"
  ],
  "Actions": [
    {
      "Step": 1,
      "Tool": "check_partner_health",
      "Timestamp": "2026-07-08T14:45:00Z",
      "Result": {
        "Status": "Degraded",
        "HttpStatus": 503,
        "ResponseTimeMs": 8500,
        "Message": "Partner endpoint slow or overloaded"
      },
      "ActionStatus": "Success"
    },
    {
      "Step": 2,
      "Tool": "escalate_to_human",
      "Timestamp": "2026-07-08T14:45:05Z",
      "Result": {
        "EscalationId": "esc-567",
        "Status": "Escalated",
        "NotifiedTeam": "Operations Team",
        "Priority": "Critical"
      },
      "ActionStatus": "Success"
    }
  ],
  "ReasoningSummary": "Tier1 partner Walmart missing daily sync for 12+ hours. Health check shows endpoint degraded. Severity 9 requires immediate human escalation. No agent self-resolution attempted.",
  "Confidence": 0.95,
  "RequiresHumanReview": true,
  "Recommendation": "Contact Walmart technical team immediately to resolve endpoint issue",
  "ModelMetadata": {
    "AgentName": "AnomalyResolutionAgent",
    "DecisionTime": "2026-07-08T14:45:05Z",
    "TotalExecutionMs": 5234,
    "LLMProvider": "Azure AI Foundry"
  },
  "RequestId": "req-7x34k9f2"
}
```

**Response Field Definitions**:

| Field | Type | Description |
|-------|------|-------------|
| `TraceId` | UUID | Unique ID for this resolution trace (audit trail) |
| `ResolutionStatus` | String | "Resolved", "Escalated", "Deferred", or "Failed" |
| `ToolsInvoked` | Array | List of tool names the agent called |
| `Actions` | Array | Detailed results from each tool call |
| `Actions[].Step` | Integer | Execution order (1, 2, 3...) |
| `Actions[].Tool` | String | Tool name ("check_partner_health", "open_internal_ticket", etc.) |
| `Actions[].Result` | Object | Tool's return value (structure varies by tool) |
| `Actions[].ActionStatus` | String | "Success", "Failed", "Timeout" |
| `ReasoningSummary` | String | Why agent made this decision (no hidden chain-of-thought) |
| `Confidence` | Float | 0.0-1.0 confidence in the decision |
| `RequiresHumanReview` | Boolean | Should this escalate regardless of status? |

---

### Resolution Status Meanings

| Status | Meaning | Next Step |
|--------|---------|-----------|
| **Resolved** | Agent fixed the problem or confirmed it's resolved | Close anomaly, monitor |
| **Escalated** | Agent determined human intervention needed | Ops team investigates |
| **Deferred** | Not enough information to decide, continue monitoring | Retry later |
| **Failed** | Agent couldn't complete (e.g., all tools failed) | Manual intervention |

---

### Agent Decision Logic (For Interview Explanation)

**Decision Tree**:
```
IF Severity >= 9 AND PartnerTier = Tier1
  → AUTO-ESCALATE (do not attempt self-resolution)

ELSE IF Severity >= 8 AND PartnerTier = Tier1
  → TRY: check_partner_health
  → IF result is degraded or negative
     → ESCALATE
  → ELSE
     → TRY: check_sync_history

ELSE IF Severity >= 7 AND PartnerTier = Tier2
  → TRY: check_partner_health, check_sync_history
  → IF 2+ tools fail
     → ESCALATE
  → ELSE
     → TRY: open_internal_ticket or send_partner_outreach

ELSE IF Severity < 7
  → TRY all diagnostic tools
  → IF clear resolution found
     → RESOLVE
  → ELSE
     → DEFER (monitor and retry)

IF anomaly = AuthenticationFailure
  → ALWAYS escalate (requires credential review)

IF multiple repeated failures
  → ALWAYS escalate (pattern indicates systemic issue)
```

---

### Tools Available to Agent

#### Tool 1: check_partner_health

**Purpose**: Is the partner endpoint available and healthy?

**Response (Healthy)**:
```json
{
  "Status": "Healthy",
  "PartnerEndpoint": "https://edi-gateway-walmart.example.com",
  "HttpStatus": 200,
  "ResponseTimeMs": 145,
  "Message": "Partner endpoint responding normally",
  "UpSince": "2026-07-07T08:00:00Z"
}
```

**Response (Degraded)**:
```json
{
  "Status": "Degraded",
  "PartnerEndpoint": "https://edi-gateway-walmart.example.com",
  "HttpStatus": 503,
  "ResponseTimeMs": 8500,
  "Message": "Partner endpoint slow or overloaded",
  "RecentErrors": ["Connection timeout", "Service unavailable"]
}
```

---

#### Tool 2: check_sync_history

**Purpose**: What is the historical sync pattern and recent status?

**Response**:
```json
{
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "LastSuccessfulSync": "2026-07-06T16:00:00Z",
  "LastFailedSync": null,
  "SuccessRate": "98%",
  "AverageLatencyMs": 240,
  "RecentSyncsLast7Days": 7,
  "FailuresLast7Days": 0,
  "Trend": "Stable",
  "RecentErrors": [],
  "Message": "Walmart has healthy sync pattern (98% success rate over 7 days)"
}
```

---

#### Tool 3: open_internal_ticket

**Purpose**: Create support ticket for investigation and tracking

**Response**:
```json
{
  "TicketId": "TC-1024",
  "Status": "Created",
  "Priority": "High",
  "AssignedTo": "Operations Team",
  "CreatedAtUtc": "2026-07-08T14:45:00Z",
  "Title": "Walmart daily inventory sync missing for 12+ hours",
  "Description": "Tier1 partner missing expected daily sync. Agent health check returned degraded status.",
  "Message": "Ticket successfully created and assigned"
}
```

---

#### Tool 4: send_partner_outreach

**Purpose**: Send automated templated message to partner

**Response**:
```json
{
  "OutreachId": "outreach-789",
  "Status": "Sent",
  "RecipientEmail": "operations@walmart.example.com",
  "Method": "Email + Slack",
  "CreatedAtUtc": "2026-07-08T14:45:00Z",
  "Message": "We detected missing sync, investigating..."
}
```

---

#### Tool 5: escalate_to_human

**Purpose**: Notify operations team for immediate review

**Response**:
```json
{
  "EscalationId": "esc-567",
  "Status": "Escalated",
  "NotifiedTeam": "Operations Team",
  "NotificationMethod": "Email + Slack + Dashboard Alert",
  "Priority": "Critical",
  "CreatedAtUtc": "2026-07-08T14:45:00Z",
  "Message": "Escalation sent to operations team for immediate review"
}
```

---

---

## ENDPOINT 3: Anomalies List

### GET /api/v1/anomalies/list

**Purpose**: Fetch all active anomalies (for dashboard display)

**Response**:
```json
{
  "Anomalies": [
    {
      "AnomalyId": "anom-0001-0000-0000-000000000001",
      "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
      "PartnerName": "Walmart",
      "PartnerTier": "Tier1",
      "Title": "Walmart missing daily inventory sync for 12+ hours",
      "AnomalyType": "MissingExpectedSync",
      "Severity": 9,
      "Status": "Open",
      "DetectedAtUtc": "2026-07-08T02:45:00Z",
      "AgeMinutes": 120,
      "IsCritical": true,
      "RequiresImmediateAction": true
    },
    {
      "AnomalyId": "anom-0002-0000-0000-000000000002",
      "PartnerId": "28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef",
      "PartnerName": "Amazon",
      "PartnerTier": "Tier2",
      "Title": "Amazon API reporting rate limit on order events",
      "AnomalyType": "RateLimitingError",
      "Severity": 5,
      "Status": "Open",
      "DetectedAtUtc": "2026-07-08T14:15:00Z",
      "AgeMinutes": 30,
      "IsCritical": false,
      "RequiresImmediateAction": false
    }
  ],
  "TotalCount": 4,
  "OpenCount": 3,
  "CriticalCount": 1
}
```

---

## ENDPOINT 4: Partners Catalog

### GET /api/v1/partners/catalog

**Purpose**: Fetch partner configuration and tier information

**Response**:
```json
{
  "Partners": [
    {
      "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
      "PartnerName": "Walmart",
      "PartnerTier": "Tier1",
      "SourceSystem": "EDI Gateway A",
      "IntegrationFormat": "ANSI_X12",
      "ExpectedSyncCadence": "Daily 16:00 UTC",
      "IsActive": true
    },
    {
      "PartnerId": "28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef",
      "PartnerName": "Amazon",
      "PartnerTier": "Tier2",
      "SourceSystem": "API Connector B",
      "IntegrationFormat": "REST_JSON",
      "ExpectedSyncCadence": "Real-time (push)",
      "IsActive": true
    }
  ]
}
```

---

## ENDPOINT 5: Anomaly Details

### GET /api/v1/anomalies/{anomalyId}/details

**Purpose**: Get full anomaly details plus related events and history

**Response**:
```json
{
  "Anomaly": {
    "AnomalyId": "anom-0001-0000-0000-000000000001",
    "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
    "PartnerName": "Walmart",
    "PartnerTier": "Tier1",
    "Title": "Walmart missing daily inventory sync for 12+ hours",
    "AnomalyType": "MissingExpectedSync",
    "Severity": 9,
    "Status": "Open",
    "DetectedAtUtc": "2026-07-08T02:45:00Z",
    "CreatedAtUtc": "2026-07-08T02:45:00Z",
    "UpdatedAtUtc": "2026-07-08T02:45:00Z"
  },
  "RelatedEvents": [
    {
      "EventId": "evt-001",
      "EventType": "SyncMissing",
      "SourceSystem": "EDI Gateway A",
      "ExpectedAtUtc": "2026-07-07T16:00:00Z",
      "ObservedAtUtc": "2026-07-08T04:00:00Z",
      "Message": "Expected file EDI846.txt not received"
    }
  ],
  "ResolutionHistory": []
}
```

---

## ENDPOINT 6: Resolution Trace

### GET /api/v1/anomalies/{anomalyId}/trace

**Purpose**: Get the complete resolution trace (audit trail of agent actions)

**Response**:
```json
{
  "TraceId": "trace-003",
  "AnomalyId": "anom-0003-0000-0000-000000000003",
  "PartnerName": "Walmart",
  "ResolutionStatus": "Resolved",
  "StartedAtUtc": "2026-07-07T14:20:00Z",
  "CompletedAtUtc": "2026-07-07T15:25:00Z",
  "TotalExecutionMs": 3300,
  "Actions": [
    {
      "Step": 1,
      "Tool": "check_partner_health",
      "Timestamp": "2026-07-07T14:20:05Z",
      "Status": "Success",
      "Result": "Partner endpoint responding normally"
    },
    {
      "Step": 2,
      "Tool": "check_sync_history",
      "Timestamp": "2026-07-07T14:20:10Z",
      "Status": "Success",
      "Result": "Walmart's ack success rate 98%, last response 15 min ago"
    },
    {
      "Step": 3,
      "Tool": "send_partner_outreach",
      "Timestamp": "2026-07-07T14:20:15Z",
      "Status": "Success",
      "Result": "Message sent to Walmart support"
    }
  ],
  "ReasoningSummary": "Typical transient acknowledgement delay. Contacted partner. Walmart later manually sent missing EDI 997. Issue resolved.",
  "Confidence": 0.92,
  "ModelMetadata": {
    "AgentName": "AnomalyResolutionAgent",
    "LLMProvider": "Azure AI Foundry"
  }
}
```

---

## Summary of Endpoints

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/api/v1/events/analyze` | POST | Analyze and classify raw events |
| `/api/v1/anomalies/resolve-agent` | POST | Invoke agent to resolve anomaly |
| `/api/v1/anomalies/list` | GET | List all anomalies |
| `/api/v1/partners/catalog` | GET | List partner configuration |
| `/api/v1/anomalies/{id}/details` | GET | Get anomaly details + related events |
| `/api/v1/anomalies/{id}/trace` | GET | Get resolution trace (audit trail) |

---

## HTTP Status Codes Summary

| Code | Meaning | Example |
|------|---------|---------|
| `200` | Success | Event analyzed, anomaly resolved |
| `400` | Bad Request | Missing required field, invalid partner |
| `404` | Not Found | Anomaly ID doesn't exist |
| `500` | Server Error | Unhandled exception, but fallback available |
| `503` | Unavailable | AI provider timeout, but fallback used |

---

## Interview Key Points

1. **Event Analysis (`/analyze`)**: Raw events → normalized classification + severity
2. **Agent Resolution (`/resolve-agent`)**: Anomaly → agent tools → decision + trace
3. **Audit Trail**: Every action is logged in resolution trace (ReasoningSummary + Actions)
4. **Fallback**: If LLM fails, deterministic fallback keeps system working
5. **Tier-Based Decisions**: Tier1 = auto-escalate, Tier2 = try tools first
6. **Tool Results**: All tool responses are captured and validated (no hallucination)

