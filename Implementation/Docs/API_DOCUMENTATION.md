# TrueCommerce API Documentation

## Overview

The TrueCommerce API implements **Agentic Anomaly Resolution** for B2B integration platforms. The system automatically triages integration issues, uses LLM-powered reasoning to decide on resolution actions, and orchestrates operational tools to resolve anomalies.

**Base URL:** `http://localhost:5097`

**Swagger UI:** `http://localhost:5097/swagger`

## Architecture

```
Event → Triage Service → LLM Analysis → Tool Orchestration → Resolution
         (Classification)  (Reasoning)    (Execution)       (Trace)
```

## API Endpoints

### System Endpoints

#### Health Check
```
GET /health
```
Returns the operational status of the API.

**Response:**
```json
{
  "Status": "Healthy",
  "Service": "TrueCommerce.Api"
}
```

#### System Logs
```
GET /system/logs
```
Returns current snapshot of system logs (in-memory buffer).

**Response:**
```json
[
  {
    "Timestamp": "2026-07-08T10:00:00Z",
    "Level": "Information",
    "Source": "POST /events/triage",
    "Message": "Triage executed for correlation..."
  }
]
```

---

### Operational Endpoints

#### Get Partners
```
GET /operational/partners
```
Returns the list of partners in the system.

**Response:**
```json
[
  {
    "Id": "uuid",
    "PartnerCode": "TP1001",
    "PartnerName": "Walmart",
    "PartnerTier": "Tier1",
    "SourceSystem": "EDI Gateway",
    "IsActive": true
  }
]
```

#### Get Anomalies
```
GET /operational/anomalies
```
Returns the list of detected anomalies.

**Response:**
```json
[
  {
    "Id": "uuid",
    "PartnerId": "uuid",
    "Title": "Missing acknowledgement",
    "Status": "Open",
    "Severity": 4,
    "DetectedAtUtc": "2026-07-07T10:00:00Z"
  }
]
```

#### Get Events
```
GET /operational/events
```
Returns all operational events in the current working set.

---

### Core Workflow Endpoints

#### Triage Event
```
POST /events/triage
Content-Type: application/json
```

Classifies raw events into anomaly categories using deterministic rules or LLM.

**Request:**
```json
{
  "PartnerId": "uuid",
  "CorrelationId": "correlation-id",
  "SourceFormat": "EDI",
  "Events": [
    {
      "EventType": "sync_failed",
      "Timestamp": "2026-07-08T10:00:00Z",
      "Details": "Connector timeout after 30 seconds"
    }
  ]
}
```

**Response:**
```json
{
  "Id": "uuid",
  "PartnerId": "uuid",
  "CorrelationId": "correlation-id",
  "Classification": "ConnectorTimeout",
  "Severity": 6,
  "Confidence": 0.85,
  "ProviderName": "DeterministicRules",
  "ModelName": "rules-engine"
}
```

#### Resolve Anomaly
```
POST /anomalies/resolve
Content-Type: application/json
```

Orchestrates tool execution to resolve an anomaly using LLM reasoning.

**Request:**
```json
{
  "AnomalyId": "uuid",
  "PartnerId": "uuid",
  "TriageResult": {
    "CorrelationId": "correlation-id",
    "Classification": "ConnectorTimeout",
    "Severity": 6
  },
  "BusinessContext": {
    "PartnerTier": "Tier1",
    "DocumentType": "PO",
    "ExpectedCadence": "Daily"
  }
}
```

**Response:**
```json
{
  "TraceId": "uuid",
  "FinalStatus": "Resolved",
  "ToolsInvoked": ["check_partner_health", "check_sync_history"],
  "ReasoningSummary": "Partner is operational, sync history reviewed",
  "EscalationFlag": false,
  "Confidence": 0.86,
  "ProviderName": "AzureFoundry",
  "ModelName": "gpt54mini"
}
```

---

### Tool Endpoints

Tools are called by the agent orchestrator to gather information and take action.

#### Check Partner Health
```
POST /tools/check-partner-health
Content-Type: application/json
```

**Request:**
```json
{
  "PartnerId": "uuid",
  "PartnerName": "Walmart",
  "PartnerTier": "Tier1"
}
```

**Response:**
```json
{
  "ToolName": "check_partner_health",
  "Status": "success",
  "Data": {
    "is_active": true,
    "last_sync": "2026-07-08T10:00:00Z",
    "health_score": 95
  },
  "Message": "Walmart is operational"
}
```

#### Check Sync History
```
POST /tools/check-sync-history
Content-Type: application/json
```

Analyzes recent sync patterns to identify trends.

#### Open Internal Ticket
```
POST /tools/open-internal-ticket
Content-Type: application/json
```

Creates an internal support ticket for escalation.

#### Notify Partner Outreach
```
POST /tools/notify-partner-outreach
Content-Type: application/json
```

Queues notification to partner contact team.

#### Escalate to Operations
```
POST /tools/escalate-to-operations
Content-Type: application/json
```

Marks anomaly as escalated for human review.

---

### Triage History

#### Get Triage History
```
GET /operational/triage-history?partnerId={partnerId}&limit=50
```

Returns recent triage results with filtering options.

#### Get Triage By ID
```
GET /operational/triage/{id}
```

Returns a specific triage result with full details.

---

### Resolution History

#### Get Resolution History
```
GET /operational/resolution-history?partnerId={partnerId}&limit=50
```

Returns recent resolution traces with optional filtering.

#### Get Resolution By ID
```
GET /operational/resolution/{id}
```

Returns a specific resolution trace including all tool call records.

---

## Error Handling

All endpoints return standard HTTP status codes:

| Status | Meaning |
|--------|---------|
| 200 | Success |
| 400 | Bad Request (validation error) |
| 404 | Not Found |
| 500 | Internal Server Error |

**Error Response:**
```json
{
  "error": "Description of the error",
  "details": "Additional context if available"
}
```

---

## Authentication

Current implementation uses local development mode with no authentication.

For production deployment, add:
- API Key authentication
- JWT bearer tokens
- OAuth2 integration

---

## Rate Limiting

Not implemented in current version.

---

## Logging

All API calls are logged to:
- **Console:** Real-time output during development
- **Rolling Files:** `src/TrueCommerce.Api/bin/Debug/net8.0/logs/truecommerce-YYYYMMDD.log`
- **System Log Stream:** Accessible via `/system/logs` endpoint

Log format: ISO 8601 timestamps, structured JSON, enhanced with machine name and environment.

---

## LLM Integration

When Azure OpenAI is configured, the system uses LLM for:
- **Triage:** Semantic classification of events
- **Resolution Planning:** Multi-step reasoning about anomalies
- **Tool Selection:** Intelligent choice of which tools to invoke

### Configuration

**appsettings.Development.json:**
```json
{
  "Foundry": {
    "Endpoint": "https://AgenticEnvironment.services.ai.azure.com/openai/v1",
    "Deployment": "gpt54mini",
    "ApiKey": "your-api-key",
    "TimeoutSeconds": 30,
    "FallbackMode": "Enabled"
  }
}
```

### Fallback Behavior

If LLM is unavailable, system automatically falls back to deterministic rule-based classification.

---

## Workflow Examples

### Example 1: Detect and Resolve a Sync Timeout

```bash
# 1. Triage the event
curl -X POST http://localhost:5097/events/triage \
  -H "Content-Type: application/json" \
  -d '{
    "PartnerId": "partner-001",
    "CorrelationId": "sync-20260708-001",
    "SourceFormat": "EDI",
    "Events": [{
      "EventType": "sync_failed",
      "Timestamp": "2026-07-08T10:30:00Z",
      "Details": "Sync timeout after 30 seconds"
    }]
  }'

# Response: Classification = "ConnectorTimeout", Severity = 6

# 2. Resolve the anomaly
curl -X POST http://localhost:5097/anomalies/resolve \
  -H "Content-Type: application/json" \
  -d '{
    "AnomalyId": "anomaly-123",
    "PartnerId": "partner-001",
    "TriageResult": {
      "CorrelationId": "sync-20260708-001",
      "Classification": "ConnectorTimeout",
      "Severity": 6
    },
    "BusinessContext": {
      "PartnerTier": "Tier2",
      "DocumentType": "PO",
      "ExpectedCadence": "Daily"
    }
  }'

# Response: ToolsInvoked = ["check_partner_health", "check_sync_history"]
#           FinalStatus = "Resolved"
#           Confidence = 0.86
```

---

## Database Schema

The API uses SQL Server with the following core tables:

- **Partners** - Partner master data
- **RawEvents** - Unprocessed inbound events
- **CanonicalEvents** - Normalized events
- **TriagedEvents** - Classified events
- **Anomalies** - Detected anomalies
- **ResolutionTraces** - Resolution execution records
- **ToolCallRecords** - Individual tool invocation history
- **BroadcasterSettings** - Synthetic event configuration

---

## Performance Targets

| Operation | Target Latency | Notes |
|-----------|----------------|-------|
| Health Check | < 10ms | In-memory |
| Get Partners | < 50ms | Database query |
| Triage Event | < 500ms | With LLM: ~2-3s |
| Resolve Anomaly | < 2s | Tool orchestration |
| Tool Execution | < 5s | HTTP call timeout |

---

## Development

### Start Local API
```bash
cd src/TrueCommerce.Api
dotnet run
```

API runs on `http://localhost:5097`

### View Logs
```bash
tail -f src/TrueCommerce.Api/bin/Debug/net8.0/logs/truecommerce-*.log
```

### Test Endpoints
```bash
# Health check
curl http://localhost:5097/health

# Swagger UI
open http://localhost:5097/swagger
```

---

## Support

For issues or questions:
1. Check system logs at `/system/logs`
2. Review recent tool invocations in Resolution History
3. Enable debug logging by reducing `Logging.LogLevel.Default` to "Debug"
