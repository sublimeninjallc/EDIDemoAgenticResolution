# Demo Script: 60-Minute Interview Walkthrough

**Agentic Anomaly Resolution Platform - Technical Assessment**

**Date**: 2026-07-08  
**Duration**: Exactly 60 minutes  
**Audience**: Principal Architect + Team  
**Objective**: Demonstrate architecture, implementation quality, AI integration, and operational readiness

---

## PRE-DEMO CHECKLIST (Complete Before Starting)

- [ ] API running: `http://localhost:5097/health` → 200 OK
- [ ] Frontend running: `http://localhost:5173` (no errors)
- [ ] 4 anomalies displaying in dashboard
- [ ] Partner context visible on each anomaly
- [ ] Demo script printed and highlighted
- [ ] Laptop fully charged
- [ ] Screen resolution at least 1920x1080
- [ ] No notifications or interruptions

---

## SEGMENT 1: WELCOME & CONTEXT (5 MINUTES)

**[0:00-0:30] Opening**

> "Good morning. Thank you for taking the time to review this technical assessment. I've built an agentic anomaly resolution platform for B2B integration monitoring.
>
> The business problem is straightforward: Enterprise partners exchange data 24/7—purchase orders, inventory files, shipment notices. When these syncs fail silently, it disrupts fulfillment, inventory management, and customer operations. We need **automated detection and fast resolution**, not manual triage.
>
> Today I want to show you three things:
> 1. **The architecture**: How we detect anomalies, classify them, and resolve them autonomously
> 2. **The implementation**: Clean patterns, graceful degradation, audit trails
> 3. **The design judgments**: Why certain choices were made given the constraints"

**[0:30-2:00] Business Context**

> "Let me set the scene with real examples. We have thousands of trading partners—some are critical (Tier1), others are growing (Tier2).
>
> Imagine Walmart. They're our largest partner. They send us a daily inventory file at 4 PM UTC. That file contains millions of SKUs. If that file doesn't arrive by 6 PM, their fulfillment system can't restock. Orders back up. Customers see 'out of stock.' That's a financial and operational problem.
>
> Or Amazon. They push real-time order events to our API. If those events stop arriving, their marketplace listings go stale.
>
> The old approach: A human operator logs in every 4 hours, checks all 5,000 partners manually, and opens tickets for anything suspicious. That's slow and error-prone.
>
> The new approach: The system detects the anomaly automatically. It uses an LLM to classify it with confidence and severity. Then an agent investigates using approved tools—checking partner health, looking at sync history, potentially opening tickets or escalating. All auditable, all traceable."

**[2:00-5:00] Architecture Overview (Show architecture diagram)**

Display the local run topology diagram:
> "This is the local execution environment. Three layers:
>
> **Event Intelligence (Option 1)**: Raw events from partners come in—EDI documents, API calls, files. We normalize them into a canonical shape. An LLM classifies them into error categories with severity scoring. If the LLM is unavailable, we fall back to deterministic rules.
>
> **Agentic Resolution (Option 2)**: Once we have a triaged anomaly, the agent takes over. The agent has access to 5 tools—check partner health, check sync history, open tickets, notify partners, escalate to humans. The agent decides: can I resolve this, or does a human need to take over?
>
> **Audit Trail**: Every action is logged. We store what the agent did, why it decided, what the tool results were. No hidden reasoning—just evidence and decisions.
>
> This scales to Kafka + Azure SQL + Snowflake for the production environment."

---

## SEGMENT 2: DASHBOARD WALKTHROUGH (10 MINUTES)

**[5:00-6:00] Dashboard Overview**

Open http://localhost:5173 and show the main screen:

> "This is the operations dashboard. On the left, we have an anomaly queue. On the right, partner context. At the bottom, the resolution trace—a step-by-step audit trail of what the agent did.
>
> Today we have 4 anomalies in various states:
> - **Open**: Active issues needing resolution
> - **Resolved**: Successfully handled
> - **Escalated**: Handed off to humans"

**[6:00-8:00] Anomaly 1: Walmart Missing Sync (Tier1, Severity 9, Open)**

Click on the first anomaly (Walmart):

> "This is the critical case. Walmart is Tier1—our largest partner. They're missing their daily inventory sync. It's been 12 hours past the SLA.
>
> Notice:
> - **Partner**: Walmart (red badge = Tier1)
> - **Severity**: 9 out of 10 (red border—critical)
> - **Since**: 12 hours ago
> - **Status**: Open
> - **Business Impact**: 'Missing daily sync blocks inventory for millions of SKUs'
>
> Look at the partner context panel on the right:
> - Expected sync: Daily at 16:00 UTC
> - Last successful sync: 2 days ago
> - Success rate: 98%—this partner is usually reliable
>
> The question is: What does the agent do? Let's invoke it."

Click "Invoke Resolution Agent":

> "The agent sees:
> - Severity 9
> - Tier1 partner
> - Missing for 12 hours
>
> The decision is immediate: **This is too critical for self-resolution. Escalate to humans.**
>
> Look at the resolution trace at the bottom—I can walk through each step:
> 1. Analyzed the event—classified as MissingExpectedSync
> 2. Invoked check_partner_health—endpoint is degraded (HTTP 503)
> 3. Agent decision: Given the severity and health issue, escalate to operations team
> 4. Final status: Escalated with 95% confidence
>
> **The key design principle**: 'When it matters most, don't be clever—escalate to humans.' For Tier1 critical issues, the agent knows its limits."

**[8:00-10:00] Anomaly 2: Amazon Rate Limiting (Tier2, Severity 5, Open)**

Click on the second anomaly (Amazon):

> "This is different. Amazon is Tier2—a growing account. They're experiencing rate limiting on their order API. Severity 5—manageable, not critical.
>
> The agent's decision tree is different here:
> - Tier2 + Severity 5 = Try diagnostic tools
> - Don't escalate automatically
> - Try to gather context
>
> In the trace:
> 1. Checked sync history: Amazon's success rate is 98%, last successful sync 15 min ago
> 2. Rate limits are temporary—usually clear in minutes
> 3. Agent decision: Monitor and continue
>
> Notice the confidence is lower (88%) because the issue is transient. The agent doesn't escalate—it defers to monitoring."

**[10:00-12:00] Anomaly 3: Walmart Resolved (Tier1, Severity 7, Resolved)**

Click on the third anomaly (past resolved case):

> "Here's a completed example. Walmart had a missing acknowledgement issue. EDI 850 (purchase order) was received, but EDI 997 (acknowledgement) didn't come back.
>
> The agent's actions:
> 1. Checked partner health: Normal
> 2. Checked sync history: Walmart's ack rate is 98%—this is unusual
> 3. Sent partner outreach: Automated message
> 4. Opened internal ticket for tracking
>
> Later, Walmart's operations team manually sent the missing acknowledgement. The issue resolved in ~1 hour.
>
> **The audit trail shows everything**—no hidden reasoning, just facts and decisions."

**[12:00-14:00] Anomaly 4: Amazon Escalation (Tier2, Severity 8, Escalated)**

Click on the fourth anomaly (Amazon auth failure):

> "This is a nuanced case. Amazon reported an authentication failure—all API calls returning 401 Unauthorized.
>
> Severity 8, so it's serious. But it's an auth issue, which means it likely requires credential verification. Let's see what the agent did:
>
> 1. Checked partner health: Upstream API is online
> 2. Checked sync history: Last successful auth was 2 hours ago—the token probably expired
> 3. Agent realizes: **This requires credential management. I can't fix this.**
> 4. Decision: Escalate to engineering team
>
> **Why escalate?** Because auth failures involve sensitive credentials. The agent correctly knew it can't safely handle this alone. Confidence: 72%—moderate, because the diagnosis is likely correct but needs human verification.
>
> This is smart autonomous behavior: knowing when to give up and ask for help."

---

## SEGMENT 3: DEEP DIVE - CODE & PATTERNS (15 MINUTES)

**[14:00-18:00] Tool Registry Pattern**

Open the code repository:

> "Let me show you how this is implemented. The agent doesn't have arbitrary access—it only calls approved tools through a registry.
>
> In `src/TrueCommerce.Api/Application/Tools/`, each tool is a separate class:
> - `CheckPartnerHealthTool`
> - `CheckSyncHistoryTool`
> - `OpenInternalTicketTool`
> - `EscalateToHumanTool`
> - `SendPartnerOutreachTool`
>
> Each tool:
> - Takes a typed request
> - Returns a typed result
> - Is deterministic (no hallucination)
> - Is logged for audit
>
> The agent doesn't invent results. It only invokes tools and receives real results. This keeps the system honest."

**[18:00-22:00] Agentic Orchestration & Fallback**

Show `AnomalyResolutionService`:

> "Here's the orchestration layer. The agent makes decisions based on:
> - Anomaly type and severity
> - Partner tier
> - Tool results
>
> The decision tree:
> ```
> IF Severity 9 AND Tier1
>   → AUTO-ESCALATE
> ELSE IF Tier1 AND tools return concerning results
>   → ESCALATE
> ELSE IF Tier2 AND multiple tools fail
>   → ESCALATE
> ELSE
>   → Try to resolve OR defer for monitoring
> ```
>
> But what if the LLM is unavailable? Let me show the fallback path."

Show the fallback classifier:

> "This is the deterministic fallback. If Azure OpenAI is down, we don't cascade into failure. Instead:
> 1. The system catches the LLM timeout
> 2. It invokes a rule-based classifier
> 3. Same categories, same severity scoring
> 4. Results are logged with 'fallback_used' flag
>
> This is called 'graceful degradation.' The system keeps working even when dependencies fail."

**[22:00-26:00] Testing & Validation**

Show test suite:

> "We have 97 tests. Let me highlight the critical ones:
>
> 1. **Fallback Classifier Test**: When LLM fails, deterministic fallback produces correct category and severity
> 2. **Tool Orchestration Test**: Agent invokes correct tools in correct order
> 3. **High-Severity Escalation Test**: Tier1 + Severity 9 always escalates, never self-resolves
> 4. **Audit Trail Test**: Every tool call is logged with timestamp, result, status
>
> The tests validate the architecture, not just the implementation details. That matters."

---

## SEGMENT 4: ARCHITECTURE DECISIONS (12 MINUTES)

**[26:00-30:00] Why These Choices?**

Open the ADR (Architectural Decision Record):

> "I documented 15 architectural decisions. Let me walk through the most important ones:
>
> **ADR-001: Modular Monolith, Not Microservices**
> - Why: Time-boxed assessment, local-first execution
> - Trade-off: Simpler to run locally, but less scalable than distributed services
> - Future: Can split into services later if needed
>
> **ADR-004: Avoid Brokered Messaging in Assessment Build**
> - Why: Local run needs to be fast and simple
> - Trade-off: Using direct calls instead of Kafka/RabbitMQ
> - Future: Production version will use Kafka + Event Hubs
>
> **ADR-015: Defer Performance Testing to Phase 2**
> - Why: POC is for architectural proof, not production optimization
> - Trade-off: No load testing, no performance SLAs
> - Future: Phase 2 will add k6 scenarios, database tuning, profiling
>
> These decisions show judgment. I'm not hiding trade-offs—I'm stating them clearly."

**[30:00-34:00] Production Readiness**

> "Even though this is local, it's production-shaped:
> - Typed contracts (DTOs): API request/response shapes validated
> - Structured logging (Serilog): Every action is traceable
> - Migrations (EF Core): Database schema versioned, rollback-safe
> - Configuration: Environment-based, no secrets in code
> - Error handling: Explicit fallback paths, no silent failures
> - Tests: Unit + integration, covering success AND failure paths
>
> Another engineer could inherit this codebase."

**[34:00-38:00] How This Scales to Production**

Show the target architecture diagram:

> "For production on Azure:
> - **Ingestion**: Kafka or Azure Event Hubs (high-volume events)
> - **Persistence**: Azure SQL (operational state) + Snowflake (analytics)
> - **Orchestration**: Same agentic pattern, same tool registry
> - **AI**: Azure AI Foundry (deployed agent/model)
> - **Deployment**: Kubernetes or Azure Container Apps
> - **Observability**: Azure Monitor + Application Insights
>
> The code doesn't change fundamentally—just the infrastructure adapters."

---

## SEGMENT 5: QUESTIONS & CLOSE (8 MINUTES)

**[38:00-50:00] Open Questions**

Address these likely questions:

**Q: How do you prevent the agent from doing harmful things?**
> "Three layers:
> 1. Tool registry: Only approved tools, no arbitrary code execution
> 2. Policy checks: Tier-based escalation rules, not agent-decided
> 3. Audit trail: Every action is logged so we can investigate"

**Q: What happens if the LLM returns hallucinated results?**
> "Two protections:
> 1. Structured output validation: We parse the response against a JSON schema. If it doesn't match, we reject it.
> 2. Tool results take precedence: The agent uses real tool results, not invented ones.
>
> If high confidence can't be reached, we escalate to humans."

**Q: How do you prevent duplicate anomaly resolution?**
> "Idempotency:
> 1. Each anomaly has a unique ID and correlation ID
> 2. Tool invocations are deduplicated by anomaly + tool + timestamp window
> 3. If the same anomaly comes in twice, the agent re-checks context and decides if anything changed"

**Q: Can this detect false positives?**
> "The deterministic fallback helps. If the LLM is overconfident or wrong, the fallback classifier provides a second opinion. We can compare.
>
> For production, we'd add:
> 1. Human feedback loop: Operators mark resolutions as correct/incorrect
> 2. Metrics dashboard: Track false positive rate, confidence vs. actual correctness
> 3. Model retraining: Use feedback to improve classification"

**[50:00-58:00] Technical Depth**

> "Let me touch on a few more patterns:
>
> **Provider Abstraction**: The agent reasoning is pluggable. Today it's Azure OpenAI, but it could be local, another cloud provider, or deterministic. The application doesn't care.
>
> **Immutable Audit Trail**: Resolution traces are append-only. Once logged, they can't be changed. This is important for compliance.
>
> **Severity Scoring Algorithm**: Not arbitrary. Base category + Tier modifier + Age modifier. Reproducible, explainable.
>
> **Fallback Determinism**: Every fallback decision can be replayed. Same input always produces same output. This matters for testing and trust."

**[58:00-60:00] Closing**

> "To summarize:
>
> This POC demonstrates:
> 1. **Clear architectural thinking**: Separated concerns (triage vs. resolution), bounded autonomy, audit trails
> 2. **Production code practices**: Typed contracts, logging, error handling, tests, configuration hygiene
> 3. **AI integration that's safe**: Tool policies, output validation, graceful fallback, explainability
> 4. **Operational readiness**: Can scale from Docker to Kubernetes, from SQL Server to Snowflake
>
> The code is complete end-to-end. The design decisions are documented. The tests validate the critical paths.
>
> I'm confident this demonstrates the architecture judgment you're looking for. Happy to answer any remaining questions."

---

## POST-DEMO CHECKLIST

After the walkthrough:

- [ ] All anomalies explained
- [ ] Code patterns shown (tool registry, fallback, orchestration)
- [ ] Tests demonstrated
- [ ] ADRs referenced
- [ ] Production architecture described
- [ ] Questions answered without defensive tone
- [ ] Closed with clear summary

---

## KEY TALKING POINTS (Memorize)

1. "Bounded agent, not free-form chatbot"
2. "Severity is calculated, not arbitrary"
3. "When it matters most, we escalate"
4. "Every action is logged and auditable"
5. "Gracefully degrades when systems fail"
6. "This scales to production architecture"

---

## If Something Goes Wrong During Demo

**Frontend doesn't load?**
- Click Refresh
- Check: http://localhost:5173 in browser
- If not working, say: "Let me restart the frontend real quick..." (60 seconds)

**API isn't responding?**
- Verify: http://localhost:5097/health
- Say: "Database migration is running..." (wait 10 seconds)

**Specific anomaly not showing?**
- Say: "Let me refresh the data..." Click "Load Partner Events"
- If still missing, explain: "The demo data is seeded on startup. All 4 scenarios should be here."

**LLM isn't available?**
- Point to the fallback path in code: "This is why we have deterministic fallback. The system keeps working."
- Explain: "In local demo mode, we use mock AI. Production uses Azure OpenAI."

**Never say:** "This shouldn't be happening" or blame external systems
**Always say:** "This is a known trade-off..." or "Let me show you how we handle this..."

---

## Success Criteria

✅ Interviewer understands:
- What problem the system solves (missing partner syncs)
- How it detects anomalies (LLM + deterministic fallback)
- How it decides to escalate (Tier-based policy)
- Why every decision is auditable (resolution trace)
- How it scales to production (architecture diagram)

✅ Code demonstrates:
- Modular architecture
- Typed contracts
- Error handling
- Testing coverage
- Configuration management

✅ Design shows judgment:
- Trade-offs documented (ADRs)
- Constraints acknowledged (time-boxed assessment)
- Production path described (Azure/Snowflake target)

---

**Delivered with confidence, clarity, and authenticity. Good luck!**

