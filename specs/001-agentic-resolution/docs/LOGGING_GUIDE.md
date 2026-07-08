# Logging Guide: System Logs vs Operational Logs

**Purpose**: Clearly distinguish between infrastructure logging (System Logs) and business workflow logging (Operational Logs)

---

## System Logs (Infrastructure / Technical)

**What They Track**: Application health, errors, and technical events

**When to Show**: Only in "System Health" section or when troubleshooting

**Examples**:
```
2026-07-08 14:45:00.000 [INFO] API started on port 5097
2026-07-08 14:45:05.000 [INFO] Database migration completed successfully
2026-07-08 14:45:10.000 [INFO] Serilog OpenSearch sink initialized
2026-07-08 14:46:00.000 [WARN] Connection pool reached 80% capacity
2026-07-08 14:47:30.000 [ERROR] NullReferenceException in EventClassifier.ParseSegment()
2026-07-08 14:48:00.000 [ERROR] Database connection timeout - retrying in 5 seconds
```

**Severity Levels**:
- `ERROR` - Unhandled exceptions, critical failures (API down, DB unreachable)
- `WARN` - Deprecated APIs, performance warnings, connection pool warnings
- `INFO` - Startup events, configuration loaded, migrations completed
- `DEBUG` - Detailed code-flow tracing (development only)

**Who Cares**: DevOps team, system administrators, on-call engineers

---

## Operational Logs (Business / Workflow)

**What They Track**: Anomaly detection, analysis, resolution workflow, agent actions

**When to Show**: Prominently in "Resolution Trace" or "Action Log" on dashboard

**Examples**:
```
14:45:00 ANALYZED EVENT
  Partner: Walmart (Tier1)
  Event: EDI 846 inventory file missing
  Classification: MissingExpectedSync
  Severity: 9

14:45:05 INVOKED TOOL: check_partner_health
  Result: Endpoint degraded (HTTP 503)
  Response time: 8500ms

14:45:10 AGENT DECISION: Escalate
  Reason: Severity 9 + Tier1 = auto-escalate
  Action: Escalated to Operations Team

14:45:15 RESOLUTION COMPLETE
  Status: Escalated
  Confidence: 0.95
  Ticket: TC-1024 created
```

**Severity Levels**:
- `INFO` - All workflow steps (analyzed, invoked, decided, completed)
- `WARN` - Unexpected but recoverable (fallback used, tool timeout, degraded result)
- `ERROR` - Agent decision failed, escalation triggered, all tools failed

**Who Cares**: Operations team, business stakeholders, customer support

---

## Log Message Format Comparison

### System Log Example
```
Timestamp: 2026-07-08 14:23:45.123
Level: ERROR
Source: EventClassifier
Component: ParseSegmentMethod
Message: Failed to parse ANSI X12 document
Exception: FormatException: Invalid segment separator at position 42
StackTrace: [full stack trace...]
RequestId: req-5a92c1f3
Duration: 245ms
```

### Operational Log Example
```
Timestamp: 2026-07-08 14:23:46.000
Level: INFO
Source: AnomalyResolver
Activity: ToolInvoked
Partner: Walmart (Tier1)
PartnerId: 6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01
Anomaly: MissingExpectedSync
Tool: check_partner_health
Result: Endpoint Degraded
Status: Action taken by agent
Confidence: 0.95
RequestId: req-5a92c1f3
Duration: 125ms
```

---

## UI Display Rules

### ✓ Show in Dashboard (Operational Logs)
```
📋 RESOLUTION TRACE
═══════════════════════════════════════════════════════

Walmart | Missing Daily Sync | Severity 9 | Tier1 | Open

[1] 14:45:00 ANALYZED EVENT
    Classification: MissingExpectedSync | Severity: 9

[2] 14:45:05 Tool: check_partner_health
    Result: Endpoint Degraded | HTTP 503

[3] 14:45:10 AGENT DECISION: Escalate
    Reason: Tier1 critical, auto-escalate

[4] 14:45:15 COMPLETED
    Status: Escalated to Operations
    Ticket: TC-1024
    Confidence: 95%
```

### ✗ Don't Show in Main Dashboard (System Logs)
```
❌ Connection timeout at EventClassifier.ParseX12()
❌ NullReferenceException in LineReader
❌ Database connection pool warning
```

### ✓ Show in Separate "System Health" Section (If Errors)
```
🔴 SYSTEM HEALTH ALERTS (Last Hour)
═══════════════════════════════════════════════════════

[ERROR] Database connection timeout (5 min ago)
  → System retried and recovered
  → API is operational

[WARN] High API latency detected (10 min ago)
  → Response time: 8.5 seconds
  → Within acceptable range for this context
```

---

## Implementation Architecture

### System Logs (Serilog Output)
```csharp
// In Program.cs
loggerConfig
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File(
        path: Path.Combine(logDirectory, "system-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
```

**Output**: Files in `logs/system-2026-07-08.log`, `system-2026-07-09.log`, etc.

**Viewers**: Developers via file browse, Serilog UI, OpenSearch queries

---

### Operational Logs (Database Table)
```csharp
// New database table for UI display
public class OperationalEventLog
{
    public Guid Id { get; set; }
    public Guid CorrelationId { get; set; }
    public Guid? AnomalyId { get; set; }
    public Guid PartnerId { get; set; }
    public string PartnerName { get; set; }
    public string PartnerTier { get; set; }
    
    // Event classification
    public string EventType { get; set; }  // "AnalyzedEvent", "ToolInvoked", "DecisionMade"
    public string AnomalyType { get; set; }  // "MissingExpectedSync", "ValidationError", etc.
    public int Severity { get; set; }
    
    // Action taken
    public string Action { get; set; }  // "InvokedTool", "EscalatedToHuman", "Resolved"
    public string Tool { get; set; }  // Tool name if applicable
    public string ToolResult { get; set; }  // Result summary
    
    // Status
    public string Status { get; set; }  // "Success", "Failed", "InProgress"
    public decimal? Confidence { get; set; }
    
    // Message
    public string Message { get; set; }  // Human-readable summary
    public string Details { get; set; }  // JSON details if needed
    
    // Audit
    public DateTime CreatedAtUtc { get; set; }
    public string RequestId { get; set; }
}
```

**Storage**: SQL Server table, queryable by UI

**Viewers**: Operations dashboard (real-time), filtered by partner/anomaly/status

---

## Frontend Display Implementation

### System Logs Section (Optional, Errors Only)
```jsx
// Show in top-right corner if there are errors
{systemErrors.length > 0 && (
  <div className="system-health-warning">
    <h3>🔴 System Alerts</h3>
    <ul>
      {systemErrors.map(err => (
        <li key={err.id}>{err.message} ({err.timestamp})</li>
      ))}
    </ul>
  </div>
)}
```

### Operational Logs Section (Prominent)
```jsx
// Show as main trace timeline
<div className="resolution-trace">
  <h3>📋 Resolution Trace</h3>
  <div className="trace-steps">
    {operationalLogs.map((log, idx) => (
      <div key={log.id} className={`log-step log-${log.status.toLowerCase()}`}>
        <span className="step-number">[{idx + 1}]</span>
        <span className="step-time">{log.timestamp}</span>
        <span className="step-action">{log.action}</span>
        <span className="step-result">{log.toolResult || log.message}</span>
      </div>
    ))}
  </div>
</div>
```

---

## API Endpoints for Logs

### GET /api/v1/system/logs
**Purpose**: Fetch system logs (technical, for debugging)

**Response**:
```json
{
  "SystemLogs": [
    {
      "Timestamp": "2026-07-08T14:45:00Z",
      "Level": "ERROR",
      "Source": "EventClassifier",
      "Message": "Failed to parse ANSI X12 document",
      "RequestId": "req-5a92c1f3"
    }
  ],
  "TotalCount": 15,
  "ErrorCount": 2,
  "WarningCount": 5
}
```

**When to call**: Troubleshooting, on-call debugging

---

### GET /api/v1/anomalies/{id}/trace
**Purpose**: Fetch operational logs for a specific anomaly (business workflow)

**Response**:
```json
{
  "TraceId": "trace-003",
  "AnomalyId": "anom-0001-0000-0000-000000000001",
  "PartnerName": "Walmart",
  "OperationalLogs": [
    {
      "Step": 1,
      "Timestamp": "2026-07-08T14:45:00Z",
      "Activity": "AnalyzedEvent",
      "Message": "Classified: MissingExpectedSync | Severity: 9",
      "Status": "Success"
    },
    {
      "Step": 2,
      "Timestamp": "2026-07-08T14:45:05Z",
      "Activity": "ToolInvoked",
      "Tool": "check_partner_health",
      "Result": "Endpoint Degraded",
      "Status": "Success"
    }
  ]
}
```

---

## Interview Talking Points

**"There are two types of logs in this system:"**

1. **System Logs** (Technical)
   - "These track infrastructure health—API startup, database connections, errors"
   - "We show these only to engineers when something breaks"
   - "Example: 'Database connection timeout—retrying'"

2. **Operational Logs** (Business)
   - "These track what the agent did—every step in resolving the anomaly"
   - "We show these prominently to operations team"
   - "Example: 'Checked partner health → Found endpoint degraded → Escalated'"

**Key Point**: "Notice the operational trace shows **evidence** and **decisions**, not hidden AI reasoning. Everything in the trace is auditable and explainable to a human operator."

---

## Severity Color Coding

```
SYSTEM LOGS:
🟢 INFO     - Blue    - Normal operations
🟡 WARN     - Yellow  - Warning, investigate
🔴 ERROR    - Red     - Error, needs fixing

OPERATIONAL LOGS:
🟢 Success  - Green   - Tool executed successfully
🟡 Warning  - Yellow  - Fallback used or inconclusive
🔴 Critical - Red     - Escalated to human
🟦 Info     - Blue    - Analysis step completed
```

---

## Retention Policy

**System Logs**: 14 days (rolling daily files)
- Rationale: Infrastructure troubleshooting needs recent context

**Operational Logs**: 90 days (database)
- Rationale: Business audit trail and compliance requirements

**Exported to Snowflake**: All operational logs → indefinite storage
- Rationale: Analytics, trend detection, model improvement

