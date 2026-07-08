# UI Changes Guide: Phase 6 Execution

**File to modify**: `src/TrueCommerce.Web/src/App.tsx`

---

## Button/Label Renames

### Current → New

```javascript
// Current naming (too generic)
"Refresh Dashboard" → "Load Partner Events"
"Generate Messages" → "Analyze Events"  
"Run Orchestrate" → "Classify Event"
"Run Resolve" → "Invoke Resolution Agent"
"Action Log" → "Resolution Trace"

// Sidebar navigation
"Overview" → "Anomalies" (more specific)
"Activity" → "Resolution Traces" (clearer)
"Dashboard" → "Dashboard" (keep as-is)
"Logs" → "System Logs" (distinguish from operational)
```

---

## Layout Reorganization

### Current Layout
```
┌─────────────────────────────────────────┐
│ Sidebar (Navigation)                    │
├─────────────────────────────────────────┤
│ Main content area                       │
│ [Tabs for different views]              │
│                                         │
│ Action Log (bottom)                     │
└─────────────────────────────────────────┘
```

### New Layout (3-Column)
```
┌─────────────────────────────────────────────────────────────────┐
│ AGENTIC ANOMALY RESOLUTION PLATFORM                             │
├─────────┬──────────────────────────────┬──────────────────────┤
│         │                              │                      │
│ ANOMALY │  PARTNER CONTEXT             │ SYSTEM LOGS          │
│ QUEUE   │  + EVENT HISTORY             │ (errors only)        │
│         │                              │                      │
│ ┌─────┐ │ Selected Anomaly Details:   │ 🟢 Healthy           │
│ │ W   │ │ ┌──────────────────────────┐│                      │
│ │ A   │ │ │Partner: Walmart          ││                      │
│ │ L   │ │ │Tier: Tier1               ││                      │
│ │ M   │ │ │Severity: 9               ││                      │
│ │ A   │ │ │Status: Open              ││                      │
│ │ R   │ │ │Since: 12 hours           ││                      │
│ │ T   │ │ │                          ││                      │
│ │     │ │ │[Invoke Agent]            ││                      │
│ │ ─── │ │ └──────────────────────────┘│                      │
│ │     │ │                              │                      │
│ │ A   │ │ Related Events:              │                      │
│ │ M   │ │ • EDI 846 missing 12h        │                      │
│ │ A   │ │ • Last sync: 2026-07-06 16:00                      │
│ │ Z   │ │                              │                      │
│ │ O   │ │ Classification: MissingSync  │                      │
│ │ N   │ │ Remediation: Check health... │                      │
│ │     │ │                              │                      │
│ └─────┘ └──────────────────────────────┘                      │
│         │                              │                      │
├─────────┴──────────────────────────────┴──────────────────────┤
│                                                                  │
│  RESOLUTION TRACE (Full Width)                                 │
│  ┌────────────────────────────────────────────────────────────┐│
│  │ [1] 14:45:00 Analyzed event from Walmart                  ││
│  │     Classification: MissingExpectedSync | Severity: 9     ││
│  │                                                            ││
│  │ [2] 14:45:05 Tool: check_partner_health                  ││
│  │     Result: Endpoint Degraded | HTTP 503                 ││
│  │                                                            ││
│  │ [3] 14:45:10 Agent Decision: ESCALATE                    ││
│  │     Reason: Tier1 critical, auto-escalate                ││
│  │     Action: Escalated to Operations Team                 ││
│  │                                                            ││
│  │ Status: ESCALATED | Confidence: 95%                      ││
│  └────────────────────────────────────────────────────────────┘│
│                                                                  │
└──────────────────────────────────────────────────────────────────┘
```

---

## Component Changes

### 1. Anomaly Card Component

**Current**:
```jsx
<div className="anomaly-card">
  <h4>{anomaly.title}</h4>
  <p>Severity: {anomaly.severity}</p>
  <p>Status: {anomaly.status}</p>
  <button>Resolve</button>
</div>
```

**New**:
```jsx
<div className={`anomaly-card severity-${anomaly.severity}`}>
  <div className="header">
    <strong className="partner-name">{anomaly.partnerName}</strong>
    <span className={`tier-badge tier-${anomaly.partnerTier}`}>
      {anomaly.partnerTier}
    </span>
  </div>
  
  <div className="title">{anomaly.title}</div>
  
  <div className="metadata">
    <span className="severity">Severity: {anomaly.severity}</span>
    <span className="status">{anomaly.status}</span>
    <span className="age">{anomaly.ageMinutes}m ago</span>
  </div>
  
  <div className="business-impact">
    {anomaly.businessImpact}  {/* "Missing daily sync blocks inventory" */}
  </div>
  
  <div className="actions">
    <button className="btn-primary" onClick={handleInvokeAgent}>
      Invoke Agent
    </button>
    <button className="btn-secondary" onClick={handleViewDetails}>
      View Details
    </button>
  </div>
</div>
```

**CSS**:
```css
.anomaly-card {
  border-left: 4px solid #3b82f6;
  padding: 16px;
  margin: 8px 0;
  background: #f0f9ff;
  border-radius: 4px;
}

.anomaly-card.severity-9,
.anomaly-card.severity-10 {
  border-left-color: #dc2626;
  background: #fef2f2;
}

.anomaly-card.severity-5,
.anomaly-card.severity-6 {
  border-left-color: #eab308;
  background: #fef3c7;
}

.partner-name {
  font-size: 16px;
  color: #1f2937;
}

.tier-badge {
  display: inline-block;
  padding: 2px 8px;
  border-radius: 12px;
  font-size: 12px;
  font-weight: bold;
}

.tier-badge.tier-Tier1 {
  background: #dc2626;
  color: white;
}

.tier-badge.tier-Tier2 {
  background: #f59e0b;
  color: white;
}
```

---

### 2. Partner Context Panel

**New Component**:
```jsx
<div className="partner-context">
  <h3>Partner Context</h3>
  
  <div className="info-grid">
    <div className="info-item">
      <label>Partner</label>
      <value>{partner.name} ({partner.tier})</value>
    </div>
    
    <div className="info-item">
      <label>Integration Format</label>
      <value>{partner.integrationFormat}</value>
    </div>
    
    <div className="info-item">
      <label>Expected Sync</label>
      <value>{partner.expectedSyncCadence}</value>
    </div>
    
    <div className="info-item">
      <label>Last Sync</label>
      <value className={lastSyncStatus}>
        {formatTime(partner.lastSuccessfulSync)}
      </value>
    </div>
    
    <div className="info-item">
      <label>Success Rate</label>
      <value>{partner.successRate}%</value>
    </div>
    
    <div className="info-item">
      <label>Business Impact</label>
      <value>{partner.businessImpact}</value>
    </div>
  </div>
</div>
```

---

### 3. Resolution Trace Component

**Replace "Action Log" with "Resolution Trace"**:
```jsx
<div className="resolution-trace">
  <h3>📋 Resolution Trace</h3>
  
  <div className="trace-summary">
    <span className="status">Status: {trace.status}</span>
    <span className="confidence">Confidence: {trace.confidence}%</span>
  </div>
  
  <div className="trace-steps">
    {trace.actions.map((action, idx) => (
      <div key={action.step} className="trace-step">
        <span className="step-number">[{action.step}]</span>
        <span className="step-time">{formatTime(action.timestamp)}</span>
        
        {action.type === 'ToolInvoked' && (
          <>
            <span className="step-action">Tool: {action.tool}</span>
            <span className="step-result">{action.result}</span>
          </>
        )}
        
        {action.type === 'Decision' && (
          <>
            <span className="step-action">Agent Decision: {action.decision}</span>
            <span className="step-result">{action.reason}</span>
          </>
        )}
      </div>
    ))}
  </div>
  
  <div className="trace-reasoning">
    <h4>Reasoning Summary</h4>
    <p>{trace.reasoningSummary}</p>
  </div>
</div>
```

---

### 4. Logs Display (Distinguish System vs Operational)

**Replace unified logs with two sections**:
```jsx
<div className="logs-container">
  {/* System Logs (errors only) */}
  {systemErrors.length > 0 && (
    <div className="system-logs-section">
      <h3>🔴 System Health Alerts</h3>
      <div className="system-logs">
        {systemErrors.map(log => (
          <div key={log.id} className="log-line log-error">
            <span className="time">{formatTime(log.timestamp)}</span>
            <span className="level">ERROR</span>
            <span className="message">{log.message}</span>
          </div>
        ))}
      </div>
    </div>
  )}
  
  {/* Operational Logs (all steps) */}
  <div className="operational-logs-section">
    <h3>📊 Operational Events</h3>
    <div className="operational-logs">
      {operationalLogs.map(log => (
        <div key={log.id} className={`log-line log-${log.status.toLowerCase()}`}>
          <span className="time">{formatTime(log.timestamp)}</span>
          <span className="partner">{log.partner}</span>
          <span className="message">{log.message}</span>
          {log.result && <span className="result">→ {log.result}</span>}
        </div>
      ))}
    </div>
  </div>
</div>
```

**CSS**:
```css
.system-logs-section {
  background: #fef2f2;
  border: 1px solid #fca5a5;
  border-radius: 4px;
  padding: 12px;
  margin-bottom: 16px;
}

.operational-logs-section {
  background: #f0fdf4;
  border: 1px solid #86efac;
  border-radius: 4px;
  padding: 12px;
}

.log-line {
  padding: 8px;
  margin: 4px 0;
  border-left: 3px solid #3b82f6;
  background: #eff6ff;
  border-radius: 2px;
  font-family: monospace;
  font-size: 12px;
}

.log-error {
  border-left-color: #dc2626;
  background: #fef2f2;
}

.log-success {
  border-left-color: #22c55e;
  background: #f0fdf4;
}

.log-warning {
  border-left-color: #eab308;
  background: #fef3c7;
}
```

---

## Implementation Checklist

- [ ] Rename all button labels
- [ ] Update sidebar navigation labels
- [ ] Create new AnomalyCard component with partner context
- [ ] Create new PartnerContextPanel component
- [ ] Rename "Action Log" to "Resolution Trace"
- [ ] Update ResolutionTrace component to show steps clearly
- [ ] Create SystemLogsSection (errors only)
- [ ] Create OperationalLogsSection (all steps)
- [ ] Apply color coding (Tier1=red, Tier2=orange, Tier3=gray)
- [ ] Apply severity color coding
- [ ] Test: 4 anomalies display correctly
- [ ] Test: Partner context is visible and clear
- [ ] Test: Resolution trace shows all steps
- [ ] Test: System logs separate from operational logs

---

## Testing Checklist

After implementing Phase 6:

1. **Dashboard loads**
   - [ ] No errors in browser console
   - [ ] 4 anomalies visible

2. **Anomaly cards show partner context**
   - [ ] Partner name is large and prominent
   - [ ] Tier badge displays (Tier1/Tier2)
   - [ ] Severity shows with color
   - [ ] Status visible
   - [ ] Business impact text visible

3. **Clicking anomaly shows details**
   - [ ] Partner context panel opens
   - [ ] Related events display
   - [ ] Classification shown
   - [ ] Remediation suggestion visible

4. **Invoking agent works**
   - [ ] "Invoke Agent" button triggers resolution
   - [ ] Resolution trace displays with all steps
   - [ ] Each tool call shows result
   - [ ] Final decision visible
   - [ ] Confidence score displayed

5. **Logs display correctly**
   - [ ] System logs section exists (only if errors)
   - [ ] Operational logs section shows all events
   - [ ] Color coding correct
   - [ ] Timestamps visible
   - [ ] Tool results clear

6. **Demo readiness**
   - [ ] Can trace complete flow: Walmart → Event → Triage → Agent → Escalated
   - [ ] Can explain: "Why Severity 9?"
   - [ ] Can explain: "Why auto-escalate?"
   - [ ] Can show: "Here's the audit trail"

---

## Final Result

After Phase 6 completion, the dashboard should feel like a **professional operational tool**, not a demo:

- Clear partner context on every anomaly
- Business language (not technical jargon)
- Audit trail visible and understandable
- Color-coded severity
- Clear distinction between system and operational logs
- Professional styling and organization

