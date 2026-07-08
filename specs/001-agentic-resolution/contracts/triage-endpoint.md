# API Contract: POST /events/triage

**Status**: Core endpoint, production-ready | **Version**: 1.0 | **Date**: 2026-07-08

## Endpoint

```
POST /events/triage
Content-Type: application/json
```

**Purpose**: Classify and score raw integration events into anomaly categories with severity and confidence scores

**Latency Target**: <500ms (deterministic), <3s (with LLM)

---

## Request Schema

```json
{
  "PartnerId": "string (uuid)",
  "CorrelationId": "string (max 100)",
  "SourceFormat": "string (enum: EDI, REST_API, FILE_DROP, DIRECT_API)",
  "Events": [
    {
      "EventType": "string (max 50)",
      "Timestamp": "string (iso8601 datetime)",
      "Details": "string (max 2000)"
    }
  ]
}
```

**Field Descriptions**:

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `PartnerId` | Guid | ✓ | Must reference existing Partner record |
| `CorrelationId` | String | ✓ | Client-provided ID for tracing; <100 chars; alphanumeric + hyphens |
| `SourceFormat` | Enum | ✓ | One of: EDI, REST_API, FILE_DROP, DIRECT_API |
| `Events` | Array | ✓ | At least 1 event required; max 100 events per request |
| `EventType` | String | ✓ | Describes type of issue (e.g., "sync_failed", "validation_error") |
| `Timestamp` | ISO8601 DateTime | ✓ | When event occurred in partner system |
| `Details` | String | ✓ | Error message or raw event payload; max 2000 chars |

**Validation Rules**:
- `PartnerId` must be a valid Guid matching existing Partner record (404 if not found, but triage still returns 200 with escalation status)
- `CorrelationId` must not be empty; max 100 characters
- `SourceFormat` must be one of exactly: EDI, REST_API, FILE_DROP, DIRECT_API (case-sensitive)
- `Events` array must contain 1–100 elements
- Each `EventType` must be non-empty and max 50 characters
- `Timestamp` must be valid ISO8601 format and not more than 30 days in past (sanity check)

---

## Response Schema (Success)

```json
{
  "Id": "string (uuid)",
  "PartnerId": "string (uuid)",
  "CorrelationId": "string",
  "Classification": "string (enum)",
  "Severity": "integer (1-10)",
  "Confidence": "number (0-1)",
  "ProviderName": "string (enum: DeterministicRules, AzureFoundry, ErrorClassifierLLM)",
  "ModelName": "string",
  "CreatedAtUtc": "string (iso8601 datetime)"
}
```

**Field Descriptions**:

| Field | Type | Example | Notes |
|-------|------|---------|-------|
| `Id` | Guid | `a1b2c3d4-...` | Unique triage result ID (stored for history) |
| `PartnerId` | Guid | `p1p2p3p4-...` | Echo back of request PartnerId |
| `CorrelationId` | String | `sync-20260708-001` | Echo back of request CorrelationId |
| `Classification` | String | "ConnectorTimeout" | Anomaly category; predefined enum |
| `Severity` | Integer | `6` | 1–10 scale; 1=informational, 10=critical |
| `Confidence` | Decimal | `0.85` | 0.0–1.0; higher = more certain |
| `ProviderName` | String | "DeterministicRules" | Which classifier produced result |
| `ModelName` | String | "rules-engine-v1" or "gpt-54mini" | Specific model/version used |
| `CreatedAtUtc` | ISO8601 DateTime | `2026-07-08T10:30:00Z` | Triage completion timestamp |

**Classification Enum** (valid values for `Classification`):
- `ConnectorTimeout`: Connector failed to respond within timeout
- `DataValidationFailure`: Payload failed schema/business rules validation
- `SyncMissing`: Expected sync did not arrive within expected cadence
- `AuthenticationFailure`: Credentials invalid or expired
- `PartnerInactive`: Partner marked inactive in master data
- `UnclassifiedError`: Error that doesn't fit other categories

**ProviderName Enum**:
- `DeterministicRules`: Rule-based classifier (fallback, always available)
- `ErrorClassifierLLM`: LLM-enhanced classifier (uses Azure OpenAI + deterministic fallback)
- `AzureFoundry`: Unused in triage, reserved for future LLM reasoning

---

## Response Schema (Error)

```json
{
  "error": "string",
  "details": "string (optional)",
  "statusCode": "integer (400, 404, 500)"
}
```

**Common Error Responses**:

| Status | Error | Details | Cause |
|--------|-------|---------|-------|
| 400 | "Invalid Request" | "PartnerId is required" | Missing/invalid field in request JSON |
| 400 | "Invalid CorrelationId" | "CorrelationId exceeds 100 characters" | Correlation ID validation failed |
| 404 | "Partner Not Found" | `PartnerId: <uuid>` | PartnerId does not exist (triage may still proceed with partner lookup failure handled) |
| 500 | "Classification Failed" | "Deterministic classifier error: <reason>" | Internal error in classification logic |
| 503 | "Service Unavailable" | "Database connection failed" | Transient failure; retry after 1-2 seconds |

---

## Example Requests & Responses

### Example 1: Single Sync Timeout Event (Deterministic Classification)

**Request**:
```bash
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "a1b2c3d4-1234-5678-9abc-def012345678",
    "CorrelationId": "sync-20260708-001",
    "SourceFormat": "EDI",
    "Events": [
      {
        "EventType": "sync_failed",
        "Timestamp": "2026-07-08T10:30:00Z",
        "Details": "Connector timeout after 30 seconds; no response from partner gateway"
      }
    ]
  }'
```

**Response** (200 OK):
```json
{
  "Id": "t1t2t3t4-abcd-ef01-2345-6789abcdef01",
  "PartnerId": "a1b2c3d4-1234-5678-9abc-def012345678",
  "CorrelationId": "sync-20260708-001",
  "Classification": "ConnectorTimeout",
  "Severity": 6,
  "Confidence": 0.95,
  "ProviderName": "DeterministicRules",
  "ModelName": "rules-engine-v1",
  "CreatedAtUtc": "2026-07-08T10:30:01Z"
}
```

### Example 2: Data Validation Failure (With LLM)

**Request**:
```bash
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "a1b2c3d4-1234-5678-9abc-def012345678",
    "CorrelationId": "validation-20260708-002",
    "SourceFormat": "REST_API",
    "Events": [
      {
        "EventType": "validation_error",
        "Timestamp": "2026-07-08T10:45:00Z",
        "Details": "PO payload missing required field: ShipDate. JSON Schema validation failed at $.lineItems[0]"
      }
    ]
  }'
```

**Response** (200 OK, with LLM provider):
```json
{
  "Id": "t5t6t7t8-ijkl-mnop-qrst-uvwxyzabcdef",
  "PartnerId": "a1b2c3d4-1234-5678-9abc-def012345678",
  "CorrelationId": "validation-20260708-002",
  "Classification": "DataValidationFailure",
  "Severity": 4,
  "Confidence": 0.88,
  "ProviderName": "ErrorClassifierLLM",
  "ModelName": "gpt-54mini",
  "CreatedAtUtc": "2026-07-08T10:45:02Z"
}
```

### Example 3: Missing Required Field (400 Error)

**Request** (missing CorrelationId):
```bash
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "a1b2c3d4-1234-5678-9abc-def012345678",
    "SourceFormat": "EDI",
    "Events": [...]
  }'
```

**Response** (400 Bad Request):
```json
{
  "error": "Invalid Request",
  "details": "CorrelationId is required",
  "statusCode": 400
}
```

---

## Implementation Notes

**Idempotency**: Each triage request with same PartnerId, CorrelationId, and Events should produce consistent Classification and Severity (modulo LLM randomness). Store CorrelationId in database to prevent duplicate processing.

**Fallback Behavior**: 
- If LLM is configured but times out (>3s), deterministic classifier is used automatically
- Response `ProviderName` reflects which classifier actually produced result
- Client should NOT retry on LLM timeout; response will be successful with fallback classification

**Rate Limiting**: Not implemented in v1. Future phase may add per-partner rate limits.

**Monitoring**: Log every triage request (PartnerId, CorrelationId, Classification, Severity, ProviderName) to Serilog for observability.
