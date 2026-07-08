# Interview Data Model: Clear Narrative for Agentic Anomaly Resolution

**Purpose**: Define realistic, interview-ready data that tells a clear story about anomaly detection and agent-based resolution

**Key Principle**: Every anomaly should answer: "Which partner? Why does it matter? What should the agent do?"

---

## Partner Catalog (2 Strategic Examples)

### Partner 1: Walmart (Tier1 - Highest Priority)

**Profile**:
- **PartnerId**: `6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01`
- **PartnerName**: `Walmart`
- **PartnerTier**: `Tier1`
- **SourceSystem**: `EDI Gateway A`
- **IntegrationFormat**: `ANSI_X12`

**Operational Context**:
- **Expected Sync**: Daily inventory file (EDI 846) by **16:00 UTC**
- **Volume**: ~1,000-5,000 SKUs per sync
- **Business Impact**: "Missing daily sync blocks inventory replenishment system for entire North America distribution network"
- **SLA**: Sync must complete within 2 hours of expected time
- **Escalation Policy**: Any missing sync for Tier1 → AUTO-ESCALATE (no agent self-resolution)

---

### Partner 2: Amazon (Tier2 - Growing Account)

**Profile**:
- **PartnerId**: `28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef`
- **PartnerName**: `Amazon`
- **PartnerTier**: `Tier2`
- **SourceSystem**: `API Connector B`
- **IntegrationFormat**: `REST_JSON`

**Operational Context**:
- **Expected Sync**: Real-time order events (push notification)
- **Volume**: ~100-500 orders per day
- **Business Impact**: "Delayed order sync delays order fulfillment and affects product visibility on Amazon storefront"
- **SLA**: Order events should arrive within 15 minutes
- **Escalation Policy**: Severity 6+ → Try tools, escalate if multiple failures

---

## Anomaly Scenarios (4 Interview Stories)

### Anomaly 1: Walmart Missing Daily Sync (HIGH SEVERITY, REQUIRES ESCALATION)

**Why This Matters**: Shows the system detecting a critical business problem with a high-value partner

**Details**:
- **AnomalyId**: `anom-001-walmart-sync`
- **Partner**: Walmart (Tier1)
- **AnomalyType**: `MissingExpectedSync`
- **Title**: "Walmart missing daily inventory sync for 12+ hours"
- **Severity**: `9` (Base: 6 + Tier1: +2 + Age 12h: +2 = 10, clamped to 9)
- **Status**: `Open`
- **DetectedAt**: 2 hours ago
- **Expected Behavior**: EDI 846 inventory file at 16:00 UTC
- **Actual Behavior**: No file received since 2026-07-06 14:00 UTC

**Expected Agent Behavior**:
1. Receive anomaly with Severity 9 + Tier1
2. Decision: "This is critical Tier1 → Escalate immediately"
3. Tools to invoke:
   - `check_partner_health` → Result: "Endpoint degraded"
   - `escalate_to_human` → Result: "Escalated to ops team"
4. Final Status: `Escalated`
5. Confidence: `0.95` (high confidence that human review is needed)

**Demo Value**: Shows automatic escalation policy for critical partners

---

### Anomaly 2: Amazon Rate Limiting (MEDIUM SEVERITY, MANAGEABLE)

**Why This Matters**: Shows the agent taking self-directed action and recovering gracefully

**Details**:
- **AnomalyId**: `anom-002-amazon-ratelimit`
- **Partner**: Amazon (Tier2)
- **AnomalyType**: `RateLimitingError`
- **Title**: "Amazon API reporting rate limit on order events"
- **Severity**: `5` (Base: 4 + Tier2: +1 + Age <1h: +0 = 5)
- **Status**: `Open`
- **DetectedAt**: 30 minutes ago
- **Expected Behavior**: Real-time order events via API push
- **Actual Behavior**: API returning HTTP 429 (Too Many Requests)

**Expected Agent Behavior**:
1. Receive anomaly with Severity 5 + Tier2
2. Decision: "Tier2, manageable severity → Try tools"
3. Tools to invoke:
   - `check_sync_history` → Result: "Last sync 15 min ago, success rate 98%"
   - (No escalation, continue monitoring)
4. Final Status: `Resolved` or `Deferred` (monitoring)
5. Confidence: `0.88` (moderate confidence that temporary rate limit will clear)

**Demo Value**: Shows agent making smart decisions based on severity + tier

---

### Anomaly 3: Walmart Resolved Example (SHOW COMPLETION)

**Why This Matters**: Shows a complete resolution trace with human involvement

**Details**:
- **AnomalyId**: `anom-003-walmart-resolved`
- **Partner**: Walmart (Tier1)
- **AnomalyType**: `MissingAcknowledgement`
- **Title**: "Walmart missing purchase order acknowledgement (EDI 997)"
- **Severity**: `7` (Base: 7 + Tier1: +2 - Age resolved: -2 = 7)
- **Status**: `Resolved`
- **DetectedAt**: 3 hours ago
- **ResolvedAt**: 1 hour ago
- **Expected Behavior**: EDI 850 received, expect EDI 997 within 30 minutes
- **Actual Behavior**: EDI 997 missing, but manually sent by Walmart

**Resolution Trace** (Show this in UI):
```
[1] 14:20:00 ANALYZED EVENT
    Partner: Walmart (Tier1)
    Event: EDI 850 Purchase Order received
    Classification: MissingAcknowledgement
    Severity: 7

[2] 14:20:05 INVOKED: check_partner_health
    Result: Partner endpoint responding normally
    Status: Healthy

[3] 14:20:10 INVOKED: check_sync_history
    Result: Walmart's acknowledge success rate 98%, last response 15 min ago
    Status: Partner is typically responsive

[4] 14:20:15 INVOKED: send_partner_outreach
    Result: Sent automated message to Walmart support
    Status: Message queued

[5] 14:25:00 MANUAL RESOLUTION
    Walmart operations manually sent missing EDI 997
    Confirmation received from partner

RESOLUTION COMPLETE
  Status: Resolved (manual intervention by partner)
  Confidence: 0.92
  Time to Resolution: ~65 minutes
  Final Action: Ticket closed, monitoring resumed
```

**Demo Value**: Shows complete trace with tool calls + human action + resolution

---

### Anomaly 4: Amazon Escalation (SHOW WHEN HUMAN NEEDED)

**Why This Matters**: Shows escalation when the agent can't self-resolve

**Details**:
- **AnomalyId**: `anom-004-amazon-auth`
- **Partner**: Amazon (Tier2)
- **AnomalyType**: `AuthenticationFailure`
- **Title**: "Amazon authentication failure on API connector"
- **Severity**: `8` (Base: 8 + Tier2: +1 - recoverable: -1 = 8)
- **Status**: `Escalated`
- **DetectedAt**: 15 minutes ago
- **Expected Behavior**: API calls authenticate via OAuth token
- **Actual Behavior**: All API calls returning 401 Unauthorized

**Resolution Trace** (Show escalation decision):
```
[1] 14:45:00 ANALYZED EVENT
    Partner: Amazon (Tier2)
    Event: API Connector auth failure
    Classification: AuthenticationFailure
    Severity: 8

[2] 14:45:05 INVOKED: check_partner_health
    Result: Amazon API gateway online (200 OK)
    Status: Upstream service healthy

[3] 14:45:10 INVOKED: check_sync_history
    Result: Last successful auth 2 hours ago, current token expired
    Status: Possible token refresh needed

[4] 14:45:15 AGENT DECISION
    Confidence: 0.65 (moderate - likely token issue, but unclear)
    Can agent auto-resolve? NO (requires credential management)
    Decision: ESCALATE
    Reason: Severity 8 + auth failures require human verification

[5] 14:45:20 INVOKED: escalate_to_human
    Result: Escalated to Engineering Team
    Status: Ticket ENG-2847 created

ESCALATION COMPLETE
  Status: Escalated to human
  Confidence: 0.72
  Reason: Auth failures require credential verification
  Next: Awaiting human investigation
```

**Demo Value**: Shows when agent correctly decides it can't self-resolve

---

## Event Catalog (Raw Events That Trigger Anomalies)

### Event Type 1: Sync Missing
```json
{
  "EventId": "evt-001",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "EventType": "SyncMissing",
  "SourceSystem": "EDI Gateway A",
  "SourceFormat": "ANSI_X12",
  "ExpectedAtUtc": "2026-07-07T16:00:00Z",
  "ObservedAtUtc": "2026-07-08T04:00:00Z",
  "RawPayload": "Gateway alert: Expected file EDI846.txt not received",
  "Message": "Daily inventory sync from Walmart did not arrive by SLA window"
}
```

### Event Type 2: Sync Failed
```json
{
  "EventId": "evt-002",
  "PartnerId": "28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef",
  "PartnerName": "Amazon",
  "EventType": "SyncFailed",
  "SourceSystem": "API Connector B",
  "SourceFormat": "REST_JSON",
  "ObservedAtUtc": "2026-07-08T14:45:00Z",
  "HttpStatus": 401,
  "ErrorMessage": "Unauthorized: OAuth token expired",
  "Message": "API sync failed with authentication error"
}
```

### Event Type 3: Acknowledgement Missing
```json
{
  "EventId": "evt-003",
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "EventType": "AcknowledgementMissing",
  "SourceSystem": "EDI Gateway A",
  "SourceFormat": "ANSI_X12",
  "DocumentSent": "EDI850",
  "DocumentExpected": "EDI997",
  "SentAtUtc": "2026-07-07T14:00:00Z",
  "ExpectedByUtc": "2026-07-07T14:30:00Z",
  "ObservedAtUtc": "2026-07-07T16:00:00Z",
  "Message": "EDI 850 (PO) sent but no EDI 997 (acknowledgement) received"
}
```

---

## Tool Response Catalog

### Tool: check_partner_health

**Response when healthy**:
```json
{
  "Status": "Healthy",
  "PartnerEndpoint": "https://edi-gateway-walmart.example.com",
  "HttpStatus": 200,
  "ResponseTimeMs": 145,
  "LastCheckUtc": "2026-07-08T14:45:00Z",
  "Message": "Partner endpoint responding normally",
  "UpSince": "2026-07-07T08:00:00Z"
}
```

**Response when degraded**:
```json
{
  "Status": "Degraded",
  "PartnerEndpoint": "https://edi-gateway-walmart.example.com",
  "HttpStatus": 503,
  "ResponseTimeMs": 8500,
  "LastCheckUtc": "2026-07-08T14:45:00Z",
  "Message": "Partner endpoint slow or overloaded",
  "RecentErrors": ["Connection timeout", "Service unavailable"],
  "Recommendation": "Contact partner - may have infrastructure issue"
}
```

### Tool: check_sync_history

**Response - healthy partner**:
```json
{
  "PartnerId": "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
  "PartnerName": "Walmart",
  "LastSuccessfulSync": "2026-07-06T16:00:00Z",
  "LastFailedSync": "2026-07-05T16:00:00Z",
  "SuccessRate": "98%",
  "AverageLatencyMs": 240,
  "RecentSyncsLast7Days": 7,
  "FailuresLast7Days": 0,
  "Trend": "Stable",
  "RecentErrors": [],
  "Message": "Walmart has healthy sync pattern"
}
```

### Tool: open_internal_ticket

**Response - ticket created**:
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

### Tool: escalate_to_human

**Response - escalated**:
```json
{
  "EscalationId": "esc-567",
  "Status": "Escalated",
  "NotifiedTeam": "Operations Team",
  "NotificationMethod": "Email + Slack",
  "CreatedAtUtc": "2026-07-08T14:45:00Z",
  "Priority": "Critical",
  "Message": "Escalation sent to operations team for immediate review"
}
```

---

## Severity Scoring Rules (For Interview Explanation)

**Step 1: Base Category Score**
- MissingExpectedSync: 6
- SyncDelayed: 5
- SyncFailed: 7
- AcknowledgementMissing: 7
- AuthenticationFailure: 8
- ValidationError: 6
- ConnectorError: 8

**Step 2: Apply Tier Modifier**
- Tier1: +2 (highest priority partners)
- Tier2: +1 (growing accounts)
- Tier3: +0 (small accounts)

**Step 3: Apply Age Modifier** (how long unresolved)
- < 1 hour: +0
- 1-6 hours: +1
- 6-24 hours: +2
- 24+ hours: +3

**Step 4: Calculate Final Severity**
```
Final = MIN(10, Base + Tier + Age)
```

**Example: Walmart Missing Sync**
```
Base (MissingSync):        6
+ Tier1 modifier:         +2
+ Age 12 hours:           +2
= 10, clamped to 9
```

**Example: Amazon Rate Limit**
```
Base (ConnectorError):     8
+ Tier2 modifier:         +1
+ Age 30 minutes:         +0
= 9, but severity perception is "manageable" (rate limits are temporary)
Displayed Severity: 5 (adjusted for recoverability)
```

---

## Escalation Policy (For Agent Decision Logic)

| Scenario | Agent Action |
|----------|--------------|
| Severity 9 + Tier1 | ALWAYS escalate (no self-resolution) |
| Severity 8 + Tier1 | Try 1 tool, escalate if result unclear |
| Severity 7 + Tier2 | Try tools, escalate if 2+ fail |
| Severity 6 + Tier2 | Try all tools, defer if no clear resolution |
| Severity < 6 | Monitor, no escalation needed |
| Auth failure | ALWAYS escalate (security/credentials required) |
| Multiple repeated failures | ALWAYS escalate (pattern indicates deeper issue) |

---

## Key Interview Narrative

**Tell This Story**:

> "We have thousands of trading partners exchanging data 24/7. Walmart and Amazon are critical partners that we can't afford to miss. When Walmart's daily sync fails, it blocks inventory management for millions of SKUs. When Amazon's orders stop coming, it affects product visibility on their storefront.
> 
> Our system detects these anomalies automatically. For Walmart (Tier1), we don't try to be clever—we escalate to humans immediately because the business impact is too high. For Amazon (Tier2), we try diagnostic tools first. If health checks show the endpoint is degraded or auth is failing, we escalate.
> 
> The key is: **The agent doesn't invent solutions. It diagnoses the problem, invokes approved tools, records evidence, and knows when to hand off to humans.**
>
> The trace shows everything—every tool call, every result, every decision. That's auditability."

---

## Success Criteria for Interview Demo

- ✅ Viewer can immediately see which partner owns each anomaly
- ✅ Viewer can explain why Walmart anomaly is Severity 9 (Tier1 + age + impact)
- ✅ Viewer can explain why Amazon anomaly is Severity 5 (Tier2, temporary)
- ✅ Viewer can trace one complete flow from event to resolution
- ✅ Viewer understands: "When does agent escalate? Why?"
- ✅ Viewer can read tool responses and understand what they mean
