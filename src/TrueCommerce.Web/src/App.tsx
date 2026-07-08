import { useEffect, useMemo, useState } from 'react'
import {
  Activity,
  AlertTriangle,
  BookOpen,
  CheckCircle2,
  ChevronRight,
  Database,
  LayoutDashboard,
  Layers3,
  RefreshCw,
  ShieldCheck,
  Sparkles,
  TrendingUp,
} from 'lucide-react'
import logoUrl from './assets/truecommerce-logo.svg'
import './App.css'

type HealthResponse = {
  Status: string
  Service: string
}

type PartnerProfile = {
  Id: string
  PartnerCode: string
  PartnerName: string
  PartnerTier: string
  SourceSystem: string
  IsActive: boolean
  ExpectedCadence: string
  LastSuccessfulSyncUtc: string
}

type AnomalySummary = {
  Id: string
  PartnerId: string
  Title: string
  Status: string
  Severity: number
  DetectedAtUtc: string
  Summary: string
}

type OperationalEventRecord = {
  Id: string
  PartnerId: string
  CorrelationId: string
  SourceSystem: string
  SourceFormat: string
  EventType: string
  ExternalReference: string
  ObservedAtUtc: string
  ReceivedAtUtc: string
  RawPayload: string
  NormalizedSummary: string
  Severity: number
  Classification: string
}

type EventsTriageResponse = {
  PartnerId: string
  CorrelationId: string
  Classification: string
  Severity: number
  Remediation: string
  AiStatus: string
  FallbackReason: string | null
  NormalizedEvents: Array<{
    EventType: string
    SourceFormat: string
    NormalizedSummary: string
  }>
}

type AnomalyResolutionResponse = {
  TraceId: string
  FinalStatus: string
  ActionsTaken: string[]
  ToolsInvoked: string[]
  ReasoningSummary: string
  EscalationFlag: boolean
  Confidence: number
}

type DashboardState = {
  Health: HealthResponse | null
  Partners: PartnerProfile[]
  Anomalies: AnomalySummary[]
  Events: OperationalEventRecord[]
}

type ActionState = {
  Triage: EventsTriageResponse | null
  Resolution: AnomalyResolutionResponse | null
}

type SystemLogEntry = {
  TimestampUtc: string
  Level: string
  Source: string
  Message: string
}

const navigation = [
  { label: 'Overview', icon: LayoutDashboard },
  { label: 'Partners', icon: BookOpen },
  { label: 'Events', icon: Activity },
  { label: 'Anomalies', icon: AlertTriangle },
  { label: 'Resolution', icon: ShieldCheck },
  { label: 'Schema', icon: Database },
  { label: 'Orchestration', icon: Layers3 },
  { label: 'API Docs', icon: BookOpen },
  { label: 'Logs', icon: TrendingUp },
]

const API_BASE_URL = import.meta.env.REACT_APP_API_URL || 'http://api:5000'

const fallbackState: DashboardState = {
  Health: { Status: 'Healthy', Service: 'TrueCommerce.Api' },
  Partners: [
    {
      Id: '6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01',
      PartnerCode: 'TP1001',
      PartnerName: 'Walmart',
      PartnerTier: 'Tier1',
      SourceSystem: 'EDI Gateway',
      IsActive: true,
      ExpectedCadence: 'Daily',
      LastSuccessfulSyncUtc: '2026-07-06T13:00:00Z',
    },
    {
      Id: '28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF',
      PartnerCode: 'TP2002',
      PartnerName: 'Amazon',
      PartnerTier: 'Tier2',
      SourceSystem: 'ERP Connector',
      IsActive: true,
      ExpectedCadence: 'Hourly',
      LastSuccessfulSyncUtc: '2026-07-07T13:30:00Z',
    },
  ],
  Anomalies: [
    {
      Id: '93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102',
      PartnerId: '6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01',
      Title: 'Missing acknowledgement',
      Status: 'Open',
      Severity: 4,
      DetectedAtUtc: '2026-07-07T14:00:00Z',
      Summary: 'EDI 850 received but expected EDI 997 acknowledgement is missing.',
    },
    {
      Id: 'A5AE4C07-90F3-4710-AC70-70FE713A8D03',
      PartnerId: '28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF',
      Title: 'Connector timeout',
      Status: 'Investigating',
      Severity: 3,
      DetectedAtUtc: '2026-07-07T14:02:00Z',
      Summary: 'ERP connector reported repeated timeout during outbound invoice update.',
    },
  ],
  Events: [
    {
      Id: 'D3B9E97F-0DF5-4C08-8A83-6CB42E3AE001',
      PartnerId: '6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01',
      CorrelationId: 'SYNC-20260707-001',
      SourceSystem: 'EDI Gateway',
      SourceFormat: 'X12',
      EventType: '997Missing',
      ExternalReference: 'PO-10492',
      ObservedAtUtc: '2026-07-07T14:00:00Z',
      ReceivedAtUtc: '2026-07-07T14:00:10Z',
      RawPayload: 'ISA*00*...',
      NormalizedSummary: 'Expected 997 acknowledgement not observed within SLA window.',
      Severity: 4,
      Classification: 'MissingAcknowledgement',
    },
    {
      Id: 'F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E002',
      PartnerId: '28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF',
      CorrelationId: 'SYNC-20260707-002',
      SourceSystem: 'ERP Connector',
      SourceFormat: 'JSON',
      EventType: 'Timeout',
      ExternalReference: 'INV-5512',
      ObservedAtUtc: '2026-07-07T14:02:00Z',
      ReceivedAtUtc: '2026-07-07T14:02:05Z',
      RawPayload: '{ "status": "timeout" }',
      NormalizedSummary: 'Outbound invoice sync retried after connector timeout.',
      Severity: 3,
      Classification: 'ConnectorTimeout',
    },
  ],
}

async function apiGet<T>(path: string): Promise<T> {
  const url = `${API_BASE_URL}${path}`
  const response = await fetch(url, { headers: { Accept: 'application/json' } })
  if (!response.ok) {
    throw new Error(`${url} responded with ${response.status}`)
  }
  return (await response.json()) as T
}

async function apiPost<T>(path: string, body: unknown): Promise<T> {
  const url = `${API_BASE_URL}${path}`
  const response = await fetch(url, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    throw new Error(`${url} responded with ${response.status}`)
  }
  return (await response.json()) as T
}

function formatUtc(value: string): string {
  return new Intl.DateTimeFormat('en-US', {
    dateStyle: 'medium',
    timeStyle: 'short',
    timeZone: 'UTC',
  }).format(new Date(value))
}

export default function App() {
  const [dashboard, setDashboard] = useState<DashboardState>(fallbackState)
  const [actionState, setActionState] = useState<ActionState>({ Triage: null, Resolution: null })
  const [loadState, setLoadState] = useState<'idle' | 'loading' | 'ready' | 'fallback'>('idle')
  const [lastRefreshUtc, setLastRefreshUtc] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [activeSection, setActiveSection] = useState('Overview')
  const [logEntries, setLogEntries] = useState<SystemLogEntry[]>([])

  const criticalCount = useMemo(
    () => dashboard.Anomalies.filter((item) => item.Severity >= 4).length,
    [dashboard.Anomalies],
  )

  const openCount = useMemo(
    () => dashboard.Anomalies.filter((item) => item.Status !== 'Resolved').length,
    [dashboard.Anomalies],
  )

  async function refreshDashboard() {
    setLoadState('loading')
    setErrorMessage(null)

    try {
      const [health, partners, anomalies, events] = await Promise.all([
        apiGet<HealthResponse>('/health'),
        apiGet<PartnerProfile[]>('/operational/partners'),
        apiGet<AnomalySummary[]>('/operational/anomalies'),
        apiGet<OperationalEventRecord[]>('/operational/events'),
      ])

      setDashboard({ Health: health, Partners: partners, Anomalies: anomalies, Events: events })
      setLoadState('ready')
      setLastRefreshUtc(new Date().toISOString())
    } catch (error) {
      setDashboard(fallbackState)
      setLoadState('fallback')
      setErrorMessage(error instanceof Error ? error.message : 'Unable to load live data.')
      setLastRefreshUtc(new Date().toISOString())
    }
  }

  async function runTriage() {
    const firstPartner = dashboard.Partners[0]
    const firstEvent = dashboard.Events[0]

    if (!firstPartner || !firstEvent) {
      return
    }

    const response = await apiPost<EventsTriageResponse>('/events/triage', {
      PartnerId: firstPartner.Id,
      CorrelationId: firstEvent.CorrelationId,
      SourceSystem: firstEvent.SourceSystem,
      SourceFormat: firstEvent.SourceFormat,
      ObservedAtUtc: firstEvent.ObservedAtUtc,
      Events: [
        {
          EventType: firstEvent.EventType,
          ExternalReference: firstEvent.ExternalReference,
          RawPayload: firstEvent.RawPayload,
          Metadata: {
            SourceFormat: firstEvent.SourceFormat,
            SourceSystem: firstEvent.SourceSystem,
          },
        },
      ],
    })

    setActionState((current) => ({ ...current, Triage: response }))
    setActiveSection('Orchestration')
  }

  async function runResolution() {
    const anomaly = dashboard.Anomalies[0]
    const partner = dashboard.Partners.find((item) => item.Id === anomaly?.PartnerId)
    const event = dashboard.Events.find((item) => item.PartnerId === anomaly?.PartnerId)

    if (!anomaly || !partner || !event || !actionState.Triage) {
      return
    }

    const response = await apiPost<AnomalyResolutionResponse>('/anomalies/resolve', {
      AnomalyId: anomaly.Id,
      PartnerId: partner.Id,
      TriageResult: actionState.Triage,
      BusinessContext: {
        PartnerTier: partner.PartnerTier,
        DocumentType: event.SourceFormat,
        ExpectedCadence: partner.ExpectedCadence,
      },
      OperatorInstructions: 'Use the current working set and record the recommended action.',
    })

    setActionState((current) => ({ ...current, Resolution: response }))
    setActiveSection('Resolution')
  }

  useEffect(() => {
    void refreshDashboard()
    const interval = window.setInterval(() => {
      void refreshDashboard()
    }, 30000)

    return () => window.clearInterval(interval)
  }, [])

  useEffect(() => {
    const syncLogs = async () => {
      try {
        const snapshot = await apiGet<SystemLogEntry[]>('/system/logs')
        setLogEntries(snapshot)
      } catch {
        setLogEntries([])
      }
    }

    void syncLogs()

    const source = new EventSource('/system/logs/stream')
    source.onmessage = (event) => {
      try {
        const entry = JSON.parse(event.data) as SystemLogEntry
        setLogEntries((current) => [...current.slice(-199), entry])
      } catch {
        // Ignore malformed stream payloads.
      }
    }

    source.onerror = () => {
      source.close()
    }

    return () => source.close()
  }, [])

  return (
    <div className="workspace">
      <aside className="sidebar">
        <div className="brand-block">
          <img className="brand-mark" src={logoUrl} alt="TrueCommerce" />
          <span className="brand-subtitle">Operational workspace</span>
        </div>

        <nav className="nav">
          {navigation.map((item) => {
            const Icon = item.icon
            const isActive = activeSection === item.label
            return (
              <button
                key={item.label}
                type="button"
                className={`nav-item ${isActive ? 'active' : ''}`}
                onClick={() => setActiveSection(item.label)}
              >
                <Icon size={16} />
                <span>{item.label}</span>
                <ChevronRight size={14} />
              </button>
            )
          })}
        </nav>

        <div className="sidebar-footer">
          <div className={`status-chip ${loadState}`}>{loadState}</div>
          <p>{dashboard.Health?.Service ?? 'TrueCommerce.Api'}</p>
          <p>{lastRefreshUtc ? formatUtc(lastRefreshUtc) : 'Pending refresh'}</p>
        </div>
      </aside>

      <main className="shell">
        <section className="topbar">
          <div>
            <p className="eyebrow">Operational control plane</p>
            <h1>TrueCommerce anomaly resolution workspace</h1>
            <p className="lede">
              A local, production-shaped web surface for partner health, event triage, anomaly
              resolution, and schema-backed execution.
            </p>
          </div>

          <div className="header-stack">
            <div className="hero-actions">
              <button className="primary-button" type="button" onClick={() => void refreshDashboard()}>
                <RefreshCw size={16} />
                Refresh
              </button>
              <button className="secondary-button" type="button" onClick={() => void runTriage()}>
                <Sparkles size={16} />
                Run triage
              </button>
              <button className="secondary-button" type="button" onClick={() => void runResolution()}>
                <ShieldCheck size={16} />
                Run resolution
              </button>
            </div>

            <div className="header-metrics">
              <div className="header-metric">
                <span>API</span>
                <strong>{dashboard.Health?.Status ?? 'Unknown'}</strong>
                <small>{dashboard.Health?.Service ?? 'TrueCommerce.Api'}</small>
              </div>
              <div className="header-metric">
                <span>Partners</span>
                <strong>{dashboard.Partners.length}</strong>
                <small>Active profiles</small>
              </div>
              <div className="header-metric">
                <span>Anomalies</span>
                <strong>{openCount}</strong>
                <small>{criticalCount} critical</small>
              </div>
              <div className="header-metric">
                <span>Refresh</span>
                <strong>{lastRefreshUtc ? formatUtc(lastRefreshUtc) : 'Pending'}</strong>
                <small>{loadState === 'fallback' ? 'Fallback data' : 'Live data'}</small>
              </div>
            </div>
          </div>
        </section>

        <section className="panel focus-panel">
          <div className="panel-heading">
            <h2>{activeSection}</h2>
            <span className="subtle">Selected workspace</span>
          </div>
          {activeSection === 'Overview' ? (
            <p className="focus-copy">
              Overview keeps the operational picture in one place: system health, partner posture,
              the active anomaly set, and the current resolution trace.
            </p>
          ) : null}
          {activeSection === 'Partners' ? (
            <p className="focus-copy">
              Partners are the external trading entities or internal source systems that exchange
              EDI, ERP, or integration events with the platform.
            </p>
          ) : null}
          {activeSection === 'Events' ? (
            <p className="focus-copy">
              Events show the raw operational records before and after normalization so the triage
              path stays visible.
            </p>
          ) : null}
          {activeSection === 'Anomalies' ? (
            <p className="focus-copy">
              Anomalies are the business-facing issues derived from operational events and tracked
              to resolution or escalation.
            </p>
          ) : null}
          {activeSection === 'Resolution' ? (
            <p className="focus-copy">
              Resolution captures the agent-assisted action, tools used, and confidence before a
              human review decision is made.
            </p>
          ) : null}
          {activeSection === 'Schema' ? (
            <p className="focus-copy">
              Schema covers the locked entities, seeded records, and code-first database model.
            </p>
          ) : null}
          {activeSection === 'Orchestration' ? (
            <p className="focus-copy">
              Orchestration shows the triage and resolution flow that the UI can exercise end to
              end.
            </p>
          ) : null}
          {activeSection === 'API Docs' ? (
            <p className="focus-copy">
              API Docs is the embedded OpenAPI surface used to inspect and exercise the current API
              contract without leaving the workspace.
            </p>
          ) : null}
          {activeSection === 'Logs' ? (
            <p className="focus-copy">
              Logs shows the current API activity feed and the actions triggered from the workspace.
            </p>
          ) : null}
        </section>

        <section className={`flow-grid ${activeSection === 'Overview' ? '' : 'compact-hide'}`}>
          <article className="panel">
            <div className="panel-heading">
              <h2>
                <Database size={18} />
                System posture
              </h2>
              <span className={`badge ${loadState}`}>{loadState}</span>
            </div>
            <div className="flow-list">
              <div className="flow-step">
                <Layers3 size={18} />
                <div>
                  <strong>Ingest</strong>
                  <p>Operational event batches enter the API and land in the relational model.</p>
                </div>
              </div>
              <div className="flow-step">
                <Activity size={18} />
                <div>
                  <strong>Normalize</strong>
                  <p>Events are triaged into canonical records with PascalCase payloads.</p>
                </div>
              </div>
              <div className="flow-step">
                <TrendingUp size={18} />
                <div>
                  <strong>Resolve</strong>
                  <p>Anomaly traces capture the recommended action, tools, and confidence.</p>
                </div>
              </div>
              <div className="flow-step">
                <AlertTriangle size={18} />
                <div>
                  <strong>Escalate</strong>
                  <p>Human review remains explicit when confidence or policy thresholds require it.</p>
                </div>
              </div>
            </div>
            {errorMessage ? <p className="error-banner">{errorMessage}</p> : null}
          </article>

          <article className="panel">
            <div className="panel-heading">
              <h2>
                <CheckCircle2 size={18} />
                Live action results
              </h2>
            </div>
            <div className="result-stack">
              <section className="result-block">
                <h3>Triage</h3>
                <pre>
                  {actionState.Triage
                    ? JSON.stringify(actionState.Triage, null, 2)
                    : 'Run triage to populate the normalized event response.'}
                </pre>
              </section>
              <section className="result-block">
                <h3>Resolution</h3>
                <pre>
                  {actionState.Resolution
                    ? JSON.stringify(actionState.Resolution, null, 2)
                    : 'Run resolution after triage to populate the trace response.'}
                </pre>
              </section>
            </div>
          </article>
        </section>

        <section className={`content-grid ${activeSection === 'Partners' ? '' : 'compact-hide'}`}>
          <article className="panel">
            <div className="panel-heading">
              <h2>Partners</h2>
              <span className="subtle">Operational catalog</span>
            </div>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Partner</th>
                    <th>Tier</th>
                    <th>Source</th>
                    <th>Cadence</th>
                    <th>Status</th>
                  </tr>
                </thead>
                <tbody>
                  {dashboard.Partners.map((partner) => (
                    <tr key={partner.Id}>
                      <td>
                        <strong>{partner.PartnerName}</strong>
                        <span>{partner.PartnerCode}</span>
                      </td>
                      <td>{partner.PartnerTier}</td>
                      <td>{partner.SourceSystem}</td>
                      <td>{partner.ExpectedCadence}</td>
                      <td>{partner.IsActive ? 'Active' : 'Inactive'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </article>

          <article className="panel">
            <div className="panel-heading">
              <h2>Anomalies</h2>
              <span className="subtle">Current working set</span>
            </div>
            <div className="stack">
              {dashboard.Anomalies.map((anomaly) => (
                <div className="list-item" key={anomaly.Id}>
                  <div className="list-item-main">
                    <strong>{anomaly.Title}</strong>
                    <p>{anomaly.Summary}</p>
                  </div>
                  <div className="pill-row">
                    <span className={`pill severity-${anomaly.Severity}`}>Severity {anomaly.Severity}</span>
                    <span className="pill">{anomaly.Status}</span>
                  </div>
                </div>
              ))}
            </div>
          </article>
        </section>

        <section className={`panel ${activeSection === 'Events' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Events</h2>
            <span className="subtle">Latest operational records</span>
          </div>
          <div className="stack">
            {dashboard.Events.map((event) => (
              <article className="event-card" key={event.Id}>
                <div className="event-header">
                  <div>
                    <strong>{event.EventType}</strong>
                    <p>{event.NormalizedSummary}</p>
                  </div>
                  <span className="pill">{event.Classification}</span>
                </div>
                <dl className="event-grid">
                  <div>
                    <dt>Correlation</dt>
                    <dd>{event.CorrelationId}</dd>
                  </div>
                  <div>
                    <dt>Source</dt>
                    <dd>{event.SourceSystem}</dd>
                  </div>
                  <div>
                    <dt>Format</dt>
                    <dd>{event.SourceFormat}</dd>
                  </div>
                  <div>
                    <dt>Observed</dt>
                    <dd>{formatUtc(event.ObservedAtUtc)}</dd>
                  </div>
                </dl>
              </article>
            ))}
          </div>
        </section>
        <section className={`content-grid ${activeSection === 'Anomalies' ? '' : 'compact-hide'}`}>
          <article className="panel">
            <div className="panel-heading">
              <h2>Anomaly summary</h2>
              <span className="subtle">{openCount} open</span>
            </div>
            <div className="stack">
              {dashboard.Anomalies.map((anomaly) => (
                <div className="list-item" key={anomaly.Id}>
                  <div className="list-item-main">
                    <strong>{anomaly.Title}</strong>
                    <p>{anomaly.Summary}</p>
                  </div>
                  <div className="pill-row">
                    <span className={`pill severity-${anomaly.Severity}`}>Severity {anomaly.Severity}</span>
                    <span className="pill">{anomaly.Status}</span>
                  </div>
                </div>
              ))}
            </div>
          </article>

          <article className="panel">
            <div className="panel-heading">
              <h2>Anomaly driver</h2>
              <span className="subtle">Business meaning</span>
            </div>
            <p className="focus-copy">
              The anomaly layer turns raw operational records into a work queue that can be triaged,
              explained, and resolved with traceability.
            </p>
          </article>
        </section>

        <section className={`panel ${activeSection === 'Resolution' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Resolution detail</h2>
            <span className="subtle">Triage then resolve</span>
          </div>
          <div className="result-stack">
            <section className="result-block">
              <h3>Triage</h3>
              <pre>
                {actionState.Triage
                  ? JSON.stringify(actionState.Triage, null, 2)
                  : 'Run triage to populate the normalized event response.'}
              </pre>
            </section>
            <section className="result-block">
              <h3>Resolution</h3>
              <pre>
                {actionState.Resolution
                  ? JSON.stringify(actionState.Resolution, null, 2)
                  : 'Run resolution after triage to populate the trace response.'}
              </pre>
            </section>
          </div>
        </section>

        <section className={`content-grid ${activeSection === 'Schema' ? '' : 'compact-hide'}`}>
          <article className="panel">
            <div className="panel-heading">
              <h2>Database</h2>
              <span className="subtle">Code-first SQL Server</span>
            </div>
            <div className="stack">
              <div className="list-item">
                <strong>Database name</strong>
                <p>TrueCommerce</p>
              </div>
              <div className="list-item">
                <strong>Server</strong>
                <p>localhost\SQLEXPRESS</p>
              </div>
              <div className="list-item">
                <strong>Model style</strong>
                <p>Entity Framework Core code-first with seeded data and migration output.</p>
              </div>
            </div>
          </article>

          <article className="panel">
            <div className="panel-heading">
              <h2>Contract notes</h2>
              <span className="subtle">Wire format</span>
            </div>
            <p className="focus-copy">
              Payloads, DTOs, and JSON output use PascalCase to match the locked design contract.
            </p>
          </article>
        </section>

        <section className={`panel ${activeSection === 'Orchestration' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Orchestration path</h2>
            <span className="subtle">Action flow</span>
          </div>
          <div className="flow-list">
            <div className="flow-step">
              <Layers3 size={18} />
              <div>
                <strong>Triaged event</strong>
                <p>Raw event data is normalized and classified into a work item.</p>
              </div>
            </div>
            <div className="flow-step">
              <Activity size={18} />
              <div>
                <strong>Resolution trace</strong>
                <p>Agent-assisted reasoning captures the recommended response and evidence.</p>
              </div>
            </div>
            <div className="flow-step">
              <TrendingUp size={18} />
              <div>
                <strong>Human review</strong>
                <p>Confidence and escalation status determine whether the item stays automated.</p>
              </div>
            </div>
          </div>
        </section>

        <section className={`panel ${activeSection === 'API Docs' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>API Docs</h2>
            <span className="subtle">Embedded Swagger</span>
          </div>
          <iframe
            title="TrueCommerce API Docs"
            className="docs-frame"
            src="http://localhost:5097/swagger"
          />
        </section>

        <section className={`panel ${activeSection === 'Logs' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Logs</h2>
            <span className="subtle">{logEntries.length} entries</span>
          </div>
          <div className="stack">
            {logEntries.slice().reverse().map((entry, index) => (
              <div className="log-item" key={`${entry.TimestampUtc}-${index}`}>
                <div className="log-meta">
                  <span className={`pill log-${entry.Level.toLowerCase()}`}>{entry.Level}</span>
                  <span>{entry.Source}</span>
                  <span>{formatUtc(entry.TimestampUtc)}</span>
                </div>
                <p>{entry.Message}</p>
              </div>
            ))}
          </div>
        </section>
      </main>
    </div>
  )
}
