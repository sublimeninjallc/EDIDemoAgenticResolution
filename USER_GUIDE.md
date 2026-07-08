# TrueCommerce Agentic Anomaly Resolution - User Guide

## 🎯 Welcome to the Platform

This guide explains how to use the TrueCommerce anomaly resolution system - a fully autonomous platform that detects, classifies, and resolves data integration issues using AI.

---

## 📊 Dashboard Sections

### Overview
- **API Status**: Shows if the API is healthy and responsive
- **Partners**: Number of active trading partners in the system
- **Anomalies**: Open and critical issues requiring attention
- **Refresh**: Timestamp of last dashboard update

### Partners
Lists all integrated trading partners with:
- Partner name and tier
- Data source system (EDI, API, ERP)
- Expected sync frequency
- Last successful sync timestamp

### Events  
Raw integration events flowing into the system:
- Event type (997Missing, Timeout, Auth Failure, etc.)
- Source system and format
- Timestamp when observed
- Raw payload for debugging

### Anomalies
Business-level issues detected:
- Issue title and description
- Severity level (1-5)
- Current status (Open, Investigating, Resolved)
- Detection timestamp

### Resolution
Automated resolution actions taken by the system:
- Which tools were invoked (CheckHealth, SendOutreach, etc.)
- Results of each tool
- Final decision (Resolved or Escalated)
- Confidence level in recommendation

### Logs
Real-time activity feed showing:
- Classification results
- Tool execution progress
- Resolution outcomes
- System status messages

---

## 🤖 How the System Works

### The Autonomous Loop (4 Stages)

**1. DETECT** - Synthetic Event Generation
- System generates test events to ensure health
- Events represent real-world failures (timeouts, missing acks, auth errors)
- Click "Refresh" to trigger detection

**2. CLASSIFY** - AI-Powered Triage
- Event is sent to Azure OpenAI LLM
- LLM analyzes event and assigns:
  - Classification (997Missing, ConnectorTimeout, etc.)
  - Severity score (1-5)
  - Remediation suggestion
- Result stored in database with full audit trail

**3. RESOLVE** - Autonomous Tool Orchestration
- For high-severity events, system decides which tools to use
- Tools available:
  - **CheckPartnerHealth**: Verify partner system status
  - **CheckSyncHistory**: Review recent sync attempts
  - **SendOutreach**: Notify partner of issue
  - **OpenTicket**: Create internal support ticket
  - **Escalate**: Route to human for manual intervention
- Tools execute in optimal sequence (decided by LLM)
- Results recorded with timestamps

**4. PERSIST** - Audit Trail
- All decisions stored permanently
- Traces show complete reasoning chain
- Queryable by partner, date, severity
- Available for compliance and analysis

---

## 🎮 Using the Dashboard

### Start Synthetic Events
1. Click "Refresh" button in top right
2. System will generate a new synthetic event
3. Event flows through full pipeline automatically
4. Watch as classification and resolution happen in real-time

### Monitor Resolution
1. Check "Anomalies" section to see detected issues
2. Click on an anomaly to see resolution trace
3. View which tools were invoked and their results
4. See final decision (resolved or escalated)

### Review History
1. Go to "Logs" section
2. Scroll through real-time activity feed
3. See full history of classifications and resolutions
4. Export logs for external analysis

### Understand Severity
- **Severity 1-2**: Informational (minor delays, expected patterns)
- **Severity 3**: Warning (timeouts, retry scenarios) - Triggers resolution
- **Severity 4-5**: Critical (missing acks, auth failures) - Always triggers resolution

---

## 📈 Key Metrics to Watch

| Metric | What It Means | What To Do |
|--------|---------------|-----------|
| API Status | System is operational | Should always be "Healthy" |
| Partner Count | Number of data sources | Higher = more data flowing |
| Open Anomalies | Issues needing attention | Escalated anomalies need review |
| Critical Anomalies | High-severity issues | Review these immediately |
| Tool Success Rate | Effectiveness of automated remediation | Higher % is better |

---

## 🔍 Reading a Resolution Trace

Click on any resolved anomaly to see:

```
Triage Result:
- Classification: 997Missing
- Severity: 4 (Critical)
- AI Status: Success

Resolution Trace:
- Iteration 1: "Partner health appears degraded, checking sync history"
  → Tool: CheckPartnerHealth → Result: Status=Degraded
  → Tool: CheckSyncHistory → Result: Last 5 syncs failed
- Iteration 2: "Outreach initiated and ticket created for human review"
  → Tool: SendOutreach → Result: Message sent
  → Tool: OpenTicket → Result: Ticket #12345 created
- Final Decision: Escalate to human (confidence: 92%)
```

---

## 💡 Tips & Tricks

- **Real-time Updates**: Dashboard updates every 30 seconds automatically
- **Timezone**: All timestamps shown in UTC
- **Filtering**: Use date range filters to find specific issues
- **Export**: Download resolution traces for audit compliance
- **Performance**: System processes events in <5 seconds end-to-end

---

## 🆘 Troubleshooting

| Issue | Solution |
|-------|----------|
| API shows "Unhealthy" | Check database connection and SQL Server status |
| Events not appearing | Click "Refresh" button to trigger event generation |
| Tools not executing | Check partner health - system may need time to connect |
| Dashboard not updating | Refresh browser page and check network connection |

---

## 📞 Support

- **API Documentation**: http://localhost:5000/swagger
- **System Logs**: Check "Logs" section in dashboard
- **Database Queries**: All data persisted in SQL Server for manual analysis

---

## 🎓 Learning More

The system demonstrates:
- **AI Integration**: LLM-powered classification and decision-making
- **Autonomous Operations**: Multi-tool orchestration without human intervention
- **Resilience**: Graceful handling of failures with audit trails
- **Production Patterns**: Proper logging, error handling, and monitoring

Start with synthetic events to understand the flow, then the system can be connected to real data sources.
