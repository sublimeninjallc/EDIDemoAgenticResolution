# API Contract: POST /anomalies/resolve

**Status**: Core endpoint, production-ready | **Version**: 1.0 | **Date**: 2026-07-08

## Endpoint

```
POST /anomalies/resolve
Content-Type: application/json
```

**Purpose**: Orchestrate operational tools and LLM reasoning to resolve a classified anomaly

**Latency Target**: <5s (including tool invocations and LLM reasoning with fallback)

---

## Request Schema

```json
{
  "AnomalyId": "string (uuid)",
  "PartnerId": "string (uuid)",
  "TriageResult": {
    "CorrelationId": "string (max 100)",
    "Classification": "string (enum)",
    "Severity": "integer (1-10)"
  },
  "BusinessContext": {
    "PartnerTier": "string (enum: Tier1, Tier2, Tier3)",
    "DocumentType": "string (max 50, e.g., PO, Invoice, ASN)",
    "ExpectedCadence": "string (enum: Daily, Weekly, Monthly, OnDemand)"
  }
}
```

**Field Descriptions**:

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `AnomalyId` | Guid | ✓ | Unique anomaly being resolved |
| `PartnerId` | Guid | ✓ | Must reference existing Partner |
| `TriageResult.CorrelationId` | String | ✓ | From triage response, for tracing |
| `TriageResult.Classification` | String | ✓ | From triage response (e.g., "ConnectorTimeout") |
| `TriageResult.Severity` | Integer | ✓ | From triage response (1-10) |
| `BusinessContext.PartnerTier` | String | ✓ | One of: Tier1, Tier2, Tier3 (affects escalation rules) |
| `BusinessContext.DocumentType` | String | ✓ | Type of business document (PO, Invoice, ASN, etc.) |
| `BusinessContext.ExpectedCadence` | String | ✓ | How often this document type syncs |

**Validation Rules**:
- `AnomalyId` must be valid Guid
- `PartnerId` must exist in Partner table (404 if not found)
- `Classification` must match triage response (data consistency)
- `Severity` must be 1–10
- `PartnerTier` must be one of: Tier1, Tier2, Tier3
- `DocumentType` and `ExpectedCadence` are informational; no strict validation but logged

---

## Response Schema (Success)

```json
{
  "TraceId": "string (uuid)",
  "FinalStatus": "string (enum: Resolved, Escalated, RequiresManualReview, PartiallyResolved)",
  "ToolsInvoked": ["string"],
  "ReasoningSummary": "string (max 2000)",
  "EscalationFlag": "boolean",
  "Confidence": "number (0-1)",
  "ProviderName": "string (enum: AzureFoundry, DeterministicResolution)",
  "ModelName": "string",
  "CompletedAtUtc": "string (iso8601 datetime)"
}
```

**Field Descriptions**:

| Field | Type | Example | Notes |
|-------|------|---------|-------|
| `TraceId` | Guid | `r1r2r3r4-...` | Unique resolution trace ID (stored for audit) |
| `FinalStatus` | Enum | "Resolved" | Outcome: Resolved, Escalated, RequiresManualReview, PartiallyResolved |
| `ToolsInvoked` | String[] | ["check_partner_health", "check_sync_history"] | List of tool names that were called |
| `ReasoningSummary` | String | "Partner is healthy (health_score=95). Sync history shows 90% success rate. Issue likely transient. Auto-resolved." | Explanation of agent reasoning |
| `EscalationFlag` | Boolean | `false` | Whether escalation was recommended |
| `Confidence` | Decimal | `0.86` | 0.0–1.0; how confident agent is in resolution |
| `ProviderName` | String | "AzureFoundry" | Which resolution agent produced result |
| `ModelName` | String | "gpt-54mini" or "rules-engine-v2" | Specific model/version used |
| `CompletedAtUtc` | ISO8601 DateTime | `2026-07-08T10:30:05Z` | Resolution completion timestamp |

**FinalStatus Enum**:
- `Resolved`: Anomaly was successfully resolved; no further action needed
- `Escalated`: Anomaly requires human intervention; ticket opened or partner notified
- `RequiresManualReview`: Agent could not determine resolution path; flagged for manual investigation
- `PartiallyResolved`: Some tools succeeded (e.g., ticket opened) but full resolution unclear

---

## Response Schema (Error)

```json
{
  "error": "string",
  "details": "string (optional)",
  "statusCode": "integer (400, 404, 500, 503)"
}
```

**Common Error Responses**:

| Status | Error | Details | Cause |
|--------|-------|---------|-------|
| 400 | "Invalid Request" | "AnomalyId is required" | Missing/invalid field in request JSON |
| 404 | "Anomaly Not Found" | `AnomalyId: <uuid>` | AnomalyId does not exist |
| 404 | "Partner Not Found" | `PartnerId: <uuid>` | PartnerId does not exist |
| 500 | "Resolution Failed" | "Tool invocation error: check_partner_health timeout" | Unrecoverable error during tool orchestration |
| 503 | "Service Unavailable" | "Database connection failed" | Transient failure; retry after 1-2 seconds |

---

## Example Requests & Responses

### Example 1: Successful Resolution (LLM Agent)

**Request**:
```bash
curl -X POST http://localhost:5097/anomalies/resolve \
  -H "Content-Type: application/json" \
  -d '{
    "AnomalyId": "a1a2a3a4-1234-5678-9abc-def012345678",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "TriageResult": {
      "CorrelationId": "sync-20260708-001",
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
  "TraceId": "t1t2t3t4-efgh-ijkl-mnop-qrstuvwxyzab",
  "FinalStatus": "Resolved",
  "ToolsInvoked": ["check_partner_health", "check_sync_history"],
  "ReasoningSummary": "Partner Walmart is operational (health_score=95). Sync history shows 9/10 successful syncs in last 24hrs. Timeout was likely transient network glitch. No action needed.",
  "EscalationFlag": false,
  "Confidence": 0.89,
  "ProviderName": "AzureFoundry",
  "ModelName": "gpt-54mini",
  "CompletedAtUtc": "2026-07-08T10:30:05Z"
}
```

### Example 2: Escalation Required

**Request**:
```bash
curl -X POST http://localhost:5097/anomalies/resolve \
  -H "Content-Type: application/json" \
  -d '{
    "AnomalyId": "a2a3a4a5-5678-9abc-def0-123456789abc",
    "PartnerId": "p1p2p3p4-1234-5678-9abc-def012345678",
    "TriageResult": {
      "CorrelationId": "auth-20260708-003",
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

**Response** (200 OK, escalated):
```json
{
  "TraceId": "t2t3t4t5-ijkl-mnop-qrst-uvwxyzabcdef",
  "FinalStatus": "Escalated",
  "ToolsInvoked": ["check_partner_health", "open_internal_ticket", "notify_partner_outreach"],
  "ReasoningSummary": "Partner API credentials appear invalid (auth check failed). Severity is high (Tier1, Invoice). Opened internal ticket INC-A2A3A4A5 and queued partner outreach notification. Credentials need manual refresh.",
  "EscalationFlag": true,
  "Confidence": 0.92,
  "ProviderName": "AzureFoundry",
  "ModelName": "gpt-54mini",
  "CompletedAtUtc": "2026-07-08T10:30:08Z"
}
```

### Example 3: Fallback to Deterministic Resolution (LLM Timeout)

**Request** (same as Example 1, but LLM is unavailable):

**Response** (200 OK, deterministic):
```json
{
  "TraceId": "t3t4t5t6-mnop-qrst-uvwx-yzabcdefghij",
  "FinalStatus": "Escalated",
  "ToolsInvoked": ["escalate_to_operations"],
  "ReasoningSummary": "LLM unavailable; deterministic agent activated. Connector timeout is high severity and affects Tier1 partner. Escalating to operations team for investigation.",
  "EscalationFlag": true,
  "Confidence": 0.70,
  "ProviderName": "DeterministicResolution",
  "ModelName": "rules-engine-v2",
  "CompletedAtUtc": "2026-07-08T10:30:03Z"
}
```

---

## Implementation Notes

**Idempotency**: If same AnomalyId is resolved twice, a new ResolutionTrace is created (retries allowed). Old trace is not deleted; audit trail grows.

**Tool Orchestration**: Agent selects 1–3 tools based on Classification and BusinessContext. Tools are invoked sequentially (not parallel) with 5s timeout per tool.

**Fallback Behavior**: 
- If LLM times out (>3s), deterministic agent takes over immediately (<2s more for fallback logic)
- Response `ProviderName` reflects which agent produced result
- Fallback automatically escalates high-severity anomalies (conservative approach when agent can't reason)

**Tool Status Values**:
- `success`: Tool returned 200 OK and produced valid response
- `timeout`: Tool invocation exceeded 5s timeout
- `error`: Tool returned non-200 status or exception
- `escalate`: Tool explicitly recommended escalation (status="escalate" from tool endpoint)

**Monitoring**: Log every resolution attempt (AnomalyId, PartnerId, FinalStatus, ToolsInvoked, ProviderName) to Serilog for observability and SLA tracking.
