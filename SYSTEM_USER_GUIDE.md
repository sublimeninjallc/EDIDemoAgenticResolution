# TrueCommerce Agentic Anomaly Resolution System - User Guide

## 📋 Table of Contents
1. [System Overview](#system-overview)
2. [Getting Started](#getting-started)
3. [Dashboard](#dashboard)
4. [Core Features](#core-features)
5. [Workflows](#workflows)
6. [Troubleshooting](#troubleshooting)

---

## System Overview

The **Agentic Anomaly Resolution (AAR)** system monitors B2B partner integration events in real-time, automatically classifies anomalies using AI/LLM, attempts intelligent resolution, and provides operators with actionable insights.

### Key Capabilities
- 🔄 **Event Lifecycle Management**: Track events from ingestion through resolution
- 🤖 **Intelligent Classification**: LLM-powered event triage and anomaly detection
- 🛠️ **Agentic Resolution**: Automated tool-based resolution attempts
- 📊 **Real-time Metrics**: Dashboard with success rates, escalation tracking
- 👥 **Partner Monitoring**: Multi-partner event and anomaly tracking
- 🔍 **Full Audit Trail**: Resolution traces and tool call records

---

## Getting Started

### Initial Setup

1. **Access the System**
   - Navigate to http://localhost:3000
   - Overview page loads automatically

2. **Verify System Health**
   - Look for "API Status" card (top-right of Overview)
   - Green = Healthy, Red = Issues
   - Last Refresh timestamp shows when data was updated

3. **Generate Test Data** (Development Only)
   - Click "Reset Data" button (clears all data)
   - Click "Generate Events" button (creates ~20 sample events)
   - Dashboard metrics populate automatically

---

## Dashboard

### 📊 Dashboard Stats Panel

Located at the top of the Overview page, showing key metrics:

| Metric | What It Means |
|--------|--------------|
| **Total Events** | All B2B integration events received |
| **Pending Events** | Events not yet triaged |
| **Triaged Events** | Events classified by AI |
| **Total Anomalies** | All detected issues |
| **Open Anomalies** | Unresolved issues |
| **Resolved Anomalies** | Successfully handled |
| **Success Rate %** | (Resolved / Total) × 100 |
| **Escalation Rate %** | (Escalated / Total) × 100 |
| **Avg Resolution Time** | Minutes from detection to resolution |

**Workflow Visualization**: Shows the pipeline flow:
```
Events → Pending Events → Triaged Events → Anomalies → Open → Resolved
```

### 🎯 Critical Status Indicators

- **Red metrics** = High escalation or low success rate
- **Green metrics** = System performing well
- **Auto-refresh** = Updates every 30 seconds during operations

---

## Core Features

### 1. Event Management (Inbox)

**Purpose**: Monitor incoming B2B integration events

**How to Use**:
1. Click "Events" in sidebar
2. View all events with:
   - Partner name
   - Event type (PO, Invoice, ASN, etc.)
   - Status (Pending, Triaged)
   - Received timestamp
   - Event ID & correlation ID

**Actions**:
- **Select event** → Shows full JSON payload
- **Triage Event** → AI classifies the event
- **View Details** → Popup with complete event information

**Statuses**:
- `Pending` = Awaiting triage
- `Triaged` = AI has classified

---

### 2. Event Triage (AI Classification)

**Purpose**: Use LLM to automatically classify events and detect anomalies

**How to Use**:
1. Select an event in the Events queue
2. Click "Triage Event" button
3. Watch status change to "Triaged"
4. AI generates:
   - Error category
   - Severity (1-5)
   - Remediation hint
   - Confidence score

**Expected Behavior**:
- Toast shows "✓ Event triaged successfully"
- Event moves to "Triaged" status
- If anomaly detected → Appears in Anomalies queue
- Dashboard updates: Pending ↓, Triaged ↑, Open Anomalies ↑

**Behind the Scenes**:
- LLM analyzes event payload
- Compares against known patterns
- Generates classification + confidence
- Creates Anomaly if confidence > threshold

---

### 3. Anomaly Management (Workqueue)

**Purpose**: Track and resolve detected integration issues

**Where to Find**:
- "Anomalies" menu item → Shows all anomalies
- Overview page → "Anomalies" panel (top-left)

**What You'll See**:

Each anomaly card displays:
```
┌─────────────────────────────┐
│ [Title]                     │
│ Severity: ⚠️⚠️⚠️ (3/5)       │
│ Status: Open | Resolved     │
│ Detected: 2024-01-15 14:23  │
│ Partner: Acme Corp          │
│                             │
│ [Resolve] [View Trace]      │
└─────────────────────────────┘
```

**Status Meanings**:
- `Open` = Unresolved issue
- `Resolved` = Issue handled
- `Escalated` = Escalated to operations team

---

### 4. Agentic Resolution

**Purpose**: Automatically attempt to resolve anomalies

**How It Works**:
1. System detects anomaly
2. Agent analyzes issue
3. Agent invokes tools:
   - `check_partner_health` → Monitor partner system status
   - `open_internal_ticket` → Create ops ticket
   - `notify_partner_outreach` → Email partner contact
   - `escalate_to_operations` → Page on-call engineer

4. Each tool returns realistic mock data
5. Agent decides: Resolved, Needs Escalation, or Manual Review

**Viewing Resolution Actions**:
1. Click "View Trace" on an anomaly
2. See "Agent Actions" panel showing:
   - Tool name
   - Status (Success, Failed)
   - Execution time
   - Response data

**Example Tool Response**:
```json
Tool: check_partner_health
Response: {
  "health_status": "Degraded",
  "uptime": "98.5%",
  "last_sync": "2024-01-15T14:15:00Z",
  "api_latency_ms": 450
}
```

---

### 5. Manual Resolution

**Purpose**: Operator can manually resolve anomalies

**How to Use**:
1. Go to "Anomalies" or click "Anomalies" panel on Overview
2. Click on an anomaly card with `Open` status
3. Green "Mark Resolved" button appears
4. Click it
5. Toast confirms: "✓ Anomaly marked as Manual-Resolved"

**What Happens**:
- Anomaly status → `Resolved`
- ResolvedAtUtc → Current timestamp
- ResolutionOutcome → `Manual-Resolved`
- Dashboard updates:
  - Open Anomalies ↓
  - Resolved Anomalies ↑
  - Success Rate % recalculates
- Previous agent trace preserved for audit

---

### 6. Partner Context

**Purpose**: Monitor partner health and activity

**What You'll See**:

| Partner | Last Sync | Events This Month | Status |
|---------|-----------|-------------------|--------|
| Acme Corp | 2m ago | 45 | 🟢 Healthy |
| GlobalTech | 1h ago | 12 | 🟡 Degraded |

**Partner Tiers**:
- `Tier 1` = Mission-critical partner
- `Tier 2` = Important partner
- `Tier 3` = Standard partner

**Actions**:
- Click partner row → See all their events & anomalies
- Monitor sync cadence
- Track event volume trends

---

## Workflows

### 🔄 Complete Resolution Workflow

```
1. Event Arrives
   ↓
2. Operator Reviews (Or Auto-Triage)
   ↓
3. AI Triages Event
   ├→ No Anomaly → Status: "Triaged" ✓
   └→ Anomaly Found → Creates in Anomalies queue
   ↓
4. Agent Attempts Resolution
   ├→ Success (Auto-Resolved) → Resolved ✓
   ├→ Needs Escalation → Escalated (Page engineer)
   └→ Unable to Auto-Resolve → Open (Waits for manual action)
   ↓
5. Operator Reviews Result
   ├→ Agrees with agent → Confirm resolution
   └→ Disagrees → Override with manual resolution
   ↓
6. Mark Resolved (if not auto)
   ↓
7. Resolution Complete - Audit Trail Saved
```

### Example: Processing an EDI 850 (PO) Event

```
Scenario: Supplier sends malformed PO

Step 1: Event Received
- System receives EDI message
- Hash validates no duplicates
- Status: "Pending"

Step 2: Triage
- LLM analyzes payload
- Detects: "Malformed EDI structure"
- Severity: 3/5
- Creates Anomaly

Step 3: Agent Resolution
- Calls check_partner_health
  → Result: "Partner API unreachable"
- Calls notify_partner_outreach
  → Result: "Email sent to supplier"
- Decision: Escalation needed
- Status: "Escalated"

Step 4: Manual Verification (if needed)
- Operator reviews agent actions
- Confirms email was sent
- Marks as "Manual-Resolved"

Step 5: Closed
- Dashboard updated
- Audit trail logged
```

---

## Troubleshooting

### ❓ Common Issues & Solutions

#### "API Status: Unhealthy"
**Problem**: Red API status indicator

**Solutions**:
1. Check if API is running: `dotnet run --project src/TrueCommerce.Api`
2. Verify connection to SQL Server
3. Check logs: Click "Operation Logs" in sidebar
4. Restart API and refresh page

#### "No events showing"
**Problem**: Events queue is empty

**Solutions**:
1. Click "Generate Events" to create test data
2. Verify database isn't cleared
3. Check that API is running
4. Try "Refresh" button (reload page)

#### "Mark Resolved button missing"
**Problem**: Can't resolve an anomaly

**Causes**:
- Anomaly is already `Resolved` (button only shows for `Open`)
- UI hasn't loaded properly (refresh page)

**Solution**:
- Make sure anomaly status is `Open`
- Try refreshing the page
- Check browser console for errors (F12)

#### "AI Triage not working"
**Problem**: "Triage Event" button does nothing

**Solutions**:
1. Verify LLM/AI service is running
2. Check event has valid JSON payload
3. Try refreshing page
4. Check browser console (F12) for errors

#### "Resolution actions not showing"
**Problem**: "View Trace" shows no agent actions

**Causes**:
- Auto-resolution didn't run yet
- Agent actions not persisted to DB

**Solution**:
1. Wait 5-10 seconds for agent to process
2. Click anomaly card again
3. Check dashboard stats updated (means processing happened)

---

### 📊 Dashboard Not Updating

**Problem**: Stats panel shows stale data

**Causes**:
1. Network connection lost
2. API crashed
3. Auto-refresh disabled

**Solutions**:
1. Click "Refresh" button manually
2. Check "Last Refresh" timestamp
3. Restart API: `dotnet run --project src/TrueCommerce.Api`
4. Open browser DevTools (F12) → Network tab → check for 500 errors

---

### 🔧 Development Debugging

**View System Logs**:
1. Click "Operation Logs" in sidebar
2. See all API calls, timestamps, and errors

**View Resolution Details**:
1. Click anomaly card
2. Click "View Trace"
3. See agent reasoning and all tool calls with responses

**Monitor Real-time Updates**:
- Dashboard auto-refreshes every 30 seconds
- Watch metrics change as events are triaged
- Stats update immediately after actions

---

## Quick Reference

### Keyboard Shortcuts
- `Ctrl/Cmd + R` = Refresh dashboard
- `Esc` = Close panels

### Sidebar Menu
| Item | Purpose |
|------|---------|
| Overview | Dashboard & system health |
| Partners | Partner profiles & activity |
| Events | Inbox of incoming events |
| Anomalies | Detected issues |
| Resolution Trace | Detailed audit trail of actions |
| Operation Logs | System event logs |
| API Docs | REST API documentation |
| Documentation | This guide |

### Color Coding
- 🟢 Green = Healthy / Success
- 🟡 Yellow = Warning / Degraded
- 🔴 Red = Critical / Error
- ⚪ Gray = Unknown / Pending

---

## Support & Feedback

For issues or feature requests:
1. Check "Operation Logs" for error details
2. Contact the development team
3. Include dashboard screenshot + error message

---

**Last Updated**: January 2026
**System Version**: 2.0 (Phase 2 - Event Resolution & Dashboard Metrics)
