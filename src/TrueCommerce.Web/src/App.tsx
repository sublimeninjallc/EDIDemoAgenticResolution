import { useEffect, useMemo, useState } from 'react'
import {
  Activity,
  AlertTriangle,
  BookOpen,
  ChevronRight,
  Database,
  FileText,
  HelpCircle,
  LayoutDashboard,
  Layers3,
  Menu,
  ShieldCheck,
  Sparkles,
  TrendingUp,
  X,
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
  AnomalyType?: string
  PartnerId: string
  CorrelationId: string
  Title: string
  Status: string
  Severity: number
  DetectedAtUtc: string
  ResolvedAtUtc?: string
  ResolutionStatus: string
  ResolutionOutcome?: string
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

type AgentToolCall = {
  ToolName: string
  Status: string
  Parameters: Record<string, unknown>
  Result: Record<string, unknown>
  ExecutedAtUtc: string
}

type AnomalyResolutionResponse = {
  TraceId: string
  FinalStatus: string
  ActionsTaken: string[]
  ToolsInvoked: string[]
  ReasoningSummary: string
  EscalationFlag: boolean
  Confidence: number
  ProviderName?: string
  ModelName?: string
  PromptVersion?: string
  FallbackReason?: string | null
  ToolCalls?: AgentToolCall[]
}

// One grouped "story" on the Agents tab: every audit entry sharing a
// CorrelationId belongs to the same event → triage → anomaly → resolution
// chain, so the operator can read exactly what happened per case.
type AuditGroup = {
  correlationId: string
  steps: AuditLogEntry[]
  lastActivityUtc: string
  event?: OperationalEventRecord
  anomaly?: AnomalySummary
}

type PartnerStats = {
  PartnerId: string
  PartnerName: string
  EventsGenerated: number
  AnomaliesCreated: number
  AnomaliesResolved: number
  SuccessRatePercent: number
  AverageResolutionTimeMinutes: number
}

type DashboardStats = {
  TotalEvents: number
  PendingEvents: number
  TriagedEvents: number
  TotalAnomalies: number
  OpenAnomalies: number
  ResolvedAnomalies: number
  EscalatedAnomalies: number
  SuccessRatePercent: number
  EscalationRatePercent: number
  AverageResolutionTimeMinutes: number
  LastRefreshUtc: string
  PartnerBreakdown: PartnerStats[]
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

type Toast = {
  id: string
  message: string
  type: 'info' | 'success' | 'error' | 'warning' | 'loading'
  duration?: number
}

type AuditLogEntry = {
  Id: string
  AnomalyId?: string
  TriagedEventId?: string
  PartnerId: string
  CorrelationId: string
  EventType: string
  Action: string
  InitialState?: string
  FinalState?: string
  LlmPromptSent?: string
  LlmResponseReceived?: string
  Reasoning?: string
  ToolName?: string
  ToolInput?: string
  ToolOutput?: string
  Success?: boolean
  ErrorMessage?: string
  ExecutedAtUtc: string
  CreatedAtUtc: string
}

// Which operator action ("button") produced an audit entry, so grouped
// timelines can label each phase with its trigger.
function auditStage(log: AuditLogEntry): 'Triage' | 'Resolution' {
  return log.EventType.startsWith('TRIAGE') || log.EventType === 'ANOMALY_CREATED' ? 'Triage' : 'Resolution'
}

const AUDIT_STAGE_TRIGGER: Record<'Triage' | 'Resolution', string> = {
  Triage: 'Triage All Events Agent',
  Resolution: 'Invoke Resolution Agent',
}

// Human-readable one-liner for each internal audit step; raw LLM/tool payloads
// stay available behind a per-step expander.
function describeAuditStep(log: AuditLogEntry): { icon: string; title: string; summary?: string } {
  switch (log.EventType) {
    case 'TRIAGE_CLASSIFICATION':
      return { icon: '📊', title: 'Triage agent classified the event', summary: log.Reasoning }
    case 'TRIAGE_STATE_CHANGE':
      return { icon: '🔄', title: `Event status: ${log.InitialState ?? '?'} → ${log.FinalState ?? '?'}`, summary: log.Reasoning }
    case 'ANOMALY_CREATED':
      return { icon: '⚠️', title: 'Anomaly created', summary: log.Reasoning }
    case 'RESOLUTION_PLANNING':
      return { icon: '🎯', title: 'Resolution agent produced a plan', summary: log.Reasoning }
    case 'TOOL_INVOCATION':
      return { icon: '🔧', title: `Tool called: ${log.ToolName ?? 'unknown'} ${log.Success === false ? '✗ failed' : '✓'}`, summary: log.ToolOutput }
    case 'RESOLUTION_STATE_CHANGE':
      return { icon: log.FinalState === 'Resolved' ? '✅' : '🚨', title: `Anomaly status: ${log.InitialState ?? 'Open'} → ${log.FinalState ?? '?'}`, summary: log.Reasoning }
    default:
      return { icon: '•', title: log.EventType, summary: log.Reasoning }
  }
}

const navigation = [
  { label: 'Overview', icon: LayoutDashboard },
  { label: 'Partners', icon: BookOpen },
  { label: 'Events', icon: Activity },
  { label: 'Anomalies', icon: AlertTriangle },
  { label: 'Agents', icon: Layers3 },
  { label: 'Resolution Trace', icon: Sparkles },
  { label: 'Operation Logs', icon: Activity, group: 'reference' },
  { label: 'API Docs', icon: BookOpen, group: 'reference' },
  { label: 'Documentation', icon: BookOpen, group: 'reference' },
  { label: 'Assignment Parity', icon: BookOpen, group: 'assessment' },
  { label: 'Deliverables', icon: FileText, group: 'assessment' },
]

const NAV_SECTIONS = new Set(navigation.map((item) => item.label))

const API_BASE_URL = import.meta.env.VITE_API_URL || `${window.location.protocol}//${window.location.hostname}:5000`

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
  }).format(new Date(value))
}

function formatPayload(raw: string): string {
  try {
    return JSON.stringify(JSON.parse(raw), null, 2)
  } catch {
    // Not JSON (e.g. raw X12 EDI segments) — show as-is.
    return raw
  }
}

export default function App() {
  const [dashboard, setDashboard] = useState<DashboardState>({
    Health: null,
    Partners: [],
    Anomalies: [],
    Events: [],
  })
  const [actionState, setActionState] = useState<ActionState>({ Triage: null, Resolution: null })
  const [loadState, setLoadState] = useState<'idle' | 'loading' | 'ready' | 'error'>('idle')
  const [lastRefreshUtc, setLastRefreshUtc] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  void [errorMessage]
  const [activeSection, setActiveSection] = useState(() => {
    // A ?section= query param (used for in-app deep links, e.g. from the
    // Assignment Parity page) takes priority over the last-used tab.
    const fromUrl = new URLSearchParams(window.location.search).get('section')
    if (fromUrl && NAV_SECTIONS.has(fromUrl)) return fromUrl
    return localStorage.getItem('activeSection') || 'Overview'
  })
  const [resolutionLogs, setResolutionLogs] = useState<string[]>([])
  const [systemLogs, setSystemLogs] = useState<SystemLogEntry[]>([])
  const [toasts, setToasts] = useState<Toast[]>([])
  const [workflowStep, setWorkflowStep] = useState<'idle' | 'generate' | 'orchestrate' | 'resolve'>('idle')
  const [isTriaging, setIsTriaging] = useState(false)
  const [isResolving, setIsResolving] = useState(false)
  const [selectedAnomalyId, setSelectedAnomalyId] = useState<string | null>(null)
  // Per-anomaly tool-call chain from the resolution agent, keyed by anomaly ID,
  // so the "tools called" chips on a card reflect that specific anomaly's run
  // even after other anomalies have since been resolved.
  const [toolCallsByAnomaly, setToolCallsByAnomaly] = useState<Record<string, AgentToolCall[]>>({})

  // Pagination state
  const [logsPage, setLogsPage] = useState(1)
  const [logsPageSize, setLogsPageSize] = useState(10)
  const [resolutionPage, setResolutionPage] = useState(1)
  const [resolutionPageSize, setResolutionPageSize] = useState(20)

  // Operation Logs filter
  const [showAllLogs, setShowAllLogs] = useState(false)

  // Dashboard stats state
  const [dashboardStats, setDashboardStats] = useState<DashboardStats | null>(null)

  // Documentation modal state
  const [showDocumentation, setShowDocumentation] = useState(false)
  const [docSection, setDocSection] = useState<'overview' | 'dashboard' | 'features' | 'workflows' | 'troubleshooting'>('overview')

  // Event filter state
  const [eventFilters, setEventFilters] = useState(() => {
    const saved = localStorage.getItem('eventFilters')
    return saved ? JSON.parse(saved) : { partner: '', eventType: '', status: '', correlationId: '' }
  })

  // Deterministic-fallback popup: set to a reason string whenever a resolution
  // was NOT produced by the LLM agent, so the operator is explicitly informed.
  const [fallbackNotice, setFallbackNotice] = useState<string | null>(null)

  // Resolution outcome modal state
  const [showOutcomeModal, setShowOutcomeModal] = useState(false)
  const [pendingResolutionId, setPendingResolutionId] = useState<string | null>(null)
  const [selectedOutcome, setSelectedOutcome] = useState<'Manual-Resolved' | 'Auto-Resolved' | 'Escalated' | 'Deferred'>('Manual-Resolved')
  const [resolutionNotes, setResolutionNotes] = useState('')

  // Agent Activity Tab state for tracking agent processing
  const [currentProcessingAnomalyId, setCurrentProcessingAnomalyId] = useState<string | null>(null)
  const [agentIterationCount, setAgentIterationCount] = useState(0)
  const [agentIsProcessing, setAgentIsProcessing] = useState(false)
  void [currentProcessingAnomalyId, setCurrentProcessingAnomalyId, agentIterationCount, setAgentIterationCount, agentIsProcessing, setAgentIsProcessing]

  // Audit trail state
  const [auditLogs, setAuditLogs] = useState<AuditLogEntry[]>([])

  // Auto-refresh countdown timers
  const [dashboardCountdown, setDashboardCountdown] = useState(120)
  const [logsCountdown, setLogsCountdown] = useState(5)

  // Mobile sidebar state
  const [sidebarOpen, setSidebarOpen] = useState(false)

  // Status filters and paging for the list sections (Events / Anomalies / Agents)
  const PAGE_SIZE = 8
  const [eventStatusFilter, setEventStatusFilter] = useState<'All' | 'Pending' | 'Triaged'>('All')
  const [eventsPage, setEventsPage] = useState(1)
  const [anomalyStatusFilter, setAnomalyStatusFilter] = useState<'All' | 'Open' | 'Resolved' | 'Escalated'>('All')
  const [anomaliesPage, setAnomaliesPage] = useState(1)
  const [agentLogFilter, setAgentLogFilter] = useState<'All' | 'Triage' | 'Anomalies' | 'Resolution' | 'Tools'>('All')
  const [agentLogsPage, setAgentLogsPage] = useState(1)

  function addLog(message: string, details?: Record<string, string>) {
    const timestamp = new Date().toLocaleTimeString()
    const logEntry = details
      ? JSON.stringify({ timestamp, message, ...details })
      : `[${timestamp}] ${message}`
    setResolutionLogs((prev) => [...prev.slice(-24), logEntry])
  }

  function showToast(message: string, type: 'info' | 'success' | 'error' | 'warning' | 'loading' = 'info', duration = 3000) {
    const id = Math.random().toString(36).substr(2, 9)
    const toast: Toast = { id, message, type, duration }
    setToasts((prev) => [...prev, toast])

    if (type !== 'loading' && duration > 0) {
      setTimeout(() => {
        setToasts((prev) => prev.filter((t) => t.id !== id))
      }, duration)
    }

    return id
  }

  function removeToast(id: string) {
    setToasts((prev) => prev.filter((t) => t.id !== id))
  }

  function handleFilterChange(filterName: string, value: string) {
    const newFilters = { ...eventFilters, [filterName]: value }
    setEventFilters(newFilters)
    localStorage.setItem('eventFilters', JSON.stringify(newFilters))
  }

  function clearFilters() {
    const emptyFilters = { partner: '', eventType: '', status: '', correlationId: '' }
    setEventFilters(emptyFilters)
    localStorage.setItem('eventFilters', JSON.stringify(emptyFilters))
  }

  const filteredEvents = useMemo(() => {
    let results = dashboard.Events
    if (eventFilters.partner) {
      const partner = dashboard.Partners.find((p) => p.PartnerCode.toLowerCase().includes(eventFilters.partner.toLowerCase()))
      if (partner) results = results.filter((e) => e.PartnerId === partner.Id)
    }
    if (eventFilters.eventType) {
      results = results.filter((e) => e.EventType.toLowerCase().includes(eventFilters.eventType.toLowerCase()))
    }
    if (eventFilters.correlationId) {
      results = results.filter((e) => e.CorrelationId.toLowerCase().includes(eventFilters.correlationId.toLowerCase()))
    }
    return results
  }, [dashboard.Events, dashboard.Partners, eventFilters])

  // Events: status chips (the Classification field carries the raw event status) + paging
  const statusFilteredEvents = useMemo(
    () => (eventStatusFilter === 'All' ? filteredEvents : filteredEvents.filter((e) => e.Classification === eventStatusFilter)),
    [filteredEvents, eventStatusFilter],
  )
  const eventsPageCount = Math.max(1, Math.ceil(statusFilteredEvents.length / PAGE_SIZE))
  const pagedEvents = useMemo(
    () => statusFilteredEvents.slice((eventsPage - 1) * PAGE_SIZE, eventsPage * PAGE_SIZE),
    [statusFilteredEvents, eventsPage],
  )

  // Anomalies: resolution-status chips + paging
  const filteredAnomalies = useMemo(
    () => (anomalyStatusFilter === 'All' ? dashboard.Anomalies : dashboard.Anomalies.filter((a) => a.ResolutionStatus === anomalyStatusFilter)),
    [dashboard.Anomalies, anomalyStatusFilter],
  )
  const anomaliesPageCount = Math.max(1, Math.ceil(filteredAnomalies.length / PAGE_SIZE))
  const pagedAnomalies = useMemo(
    () => filteredAnomalies.slice((anomaliesPage - 1) * PAGE_SIZE, anomaliesPage * PAGE_SIZE),
    [filteredAnomalies, anomaliesPage],
  )

  // Agents: workflow-stage chips over the audit log + paging
  const filteredAuditLogs = useMemo(() => {
    switch (agentLogFilter) {
      case 'Triage': return auditLogs.filter((l) => l.EventType.startsWith('TRIAGE'))
      case 'Anomalies': return auditLogs.filter((l) => l.EventType === 'ANOMALY_CREATED')
      case 'Resolution': return auditLogs.filter((l) => l.EventType.startsWith('RESOLUTION'))
      case 'Tools': return auditLogs.filter((l) => l.EventType === 'TOOL_INVOCATION')
      default: return auditLogs
    }
  }, [auditLogs, agentLogFilter])

  // Group filtered audit entries by CorrelationId so the Agents tab reads as
  // one collapsible story per case (event → triage → anomaly → resolution),
  // newest activity first, steps in chronological order inside each case.
  const auditGroups = useMemo<AuditGroup[]>(() => {
    const byCorrelation = new Map<string, AuditLogEntry[]>()
    for (const log of filteredAuditLogs) {
      const key = log.CorrelationId || 'uncorrelated'
      const bucket = byCorrelation.get(key)
      if (bucket) bucket.push(log)
      else byCorrelation.set(key, [log])
    }
    return Array.from(byCorrelation.entries())
      .map(([correlationId, logs]) => {
        const steps = [...logs].sort((a, b) => new Date(a.ExecutedAtUtc).getTime() - new Date(b.ExecutedAtUtc).getTime())
        return {
          correlationId,
          steps,
          lastActivityUtc: steps[steps.length - 1].ExecutedAtUtc,
          event: dashboard.Events.find((e) => e.CorrelationId === correlationId),
          anomaly: dashboard.Anomalies.find((a) => a.CorrelationId === correlationId),
        }
      })
      .sort((a, b) => new Date(b.lastActivityUtc).getTime() - new Date(a.lastActivityUtc).getTime())
  }, [filteredAuditLogs, dashboard.Events, dashboard.Anomalies])

  const GROUP_PAGE_SIZE = 5
  const agentLogsPageCount = Math.max(1, Math.ceil(auditGroups.length / GROUP_PAGE_SIZE))
  const pagedAuditGroups = useMemo(
    () => auditGroups.slice((agentLogsPage - 1) * GROUP_PAGE_SIZE, agentLogsPage * GROUP_PAGE_SIZE),
    [auditGroups, agentLogsPage],
  )

  // Keep the current page valid when filters change or lists shrink
  useEffect(() => { if (eventsPage > eventsPageCount) setEventsPage(1) }, [eventsPage, eventsPageCount])
  useEffect(() => { if (anomaliesPage > anomaliesPageCount) setAnomaliesPage(1) }, [anomaliesPage, anomaliesPageCount])
  useEffect(() => { if (agentLogsPage > agentLogsPageCount) setAgentLogsPage(1) }, [agentLogsPage, agentLogsPageCount])

  function renderPager(page: number, pageCount: number, setPage: (page: number) => void) {
    if (pageCount <= 1) return null
    return (
      <div className="pager">
        <button type="button" className="pager-btn" disabled={page <= 1} onClick={() => setPage(page - 1)}>← Prev</button>
        <span className="pager-info">Page {page} of {pageCount}</span>
        <button type="button" className="pager-btn" disabled={page >= pageCount} onClick={() => setPage(page + 1)}>Next →</button>
      </div>
    )
  }

  const criticalCount = useMemo(
    () => dashboard.Anomalies.filter((item) => item.Severity >= 4).length,
    [dashboard.Anomalies],
  )

  const openCount = useMemo(
    () => dashboard.Anomalies.filter((item) => item.ResolutionStatus === 'Open').length,
    [dashboard.Anomalies],
  )

  async function loadSystemLogs() {
    try {
      const logs = await apiGet<SystemLogEntry[]>('/system/logs')
      setSystemLogs(logs)
    } catch (error) {
      console.error('Failed to load system logs:', error)
    }
  }

  async function loadDashboardStats() {
    try {
      const stats = await apiGet<DashboardStats>('/operational/stats')
      setDashboardStats(stats)
    } catch (error) {
      console.error('Failed to load dashboard stats:', error)
    }
  }

  async function refreshDashboard() {
    setLoadState('loading')
    setErrorMessage(null)
    setWorkflowStep('generate')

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

      // Load dashboard stats
      await loadDashboardStats()
    } catch (error) {
      setLoadState('error')
      setErrorMessage(error instanceof Error ? error.message : 'Unable to load live data.')
      setLastRefreshUtc(new Date().toISOString())
    }
  }

  async function clearData() {
    setErrorMessage(null)
    setLoadState('loading')
    const toastId = showToast('Clearing data...', 'loading')
    // Clear resolution, system, and agent-audit logs when resetting data so
    // the Agents tab doesn't keep showing cases that no longer exist.
    setResolutionLogs([])
    setSystemLogs([])
    setAuditLogs([])

    try {
      await apiPost<{Timestamp: string; Message: string}>('/admin/clear-data', {})
      removeToast(toastId)
      showToast('✓ Data cleared successfully', 'success', 2000)
      // Refresh dashboard to show cleared state ONCE
      setTimeout(() => void refreshDashboard(), 800)
    } catch (error) {
      setLoadState('error')
      setErrorMessage(error instanceof Error ? error.message : 'Failed to clear data')
      removeToast(toastId)
      showToast('✗ Clear failed', 'error', 3000)
    }
  }

  async function generateTestData() {
    setErrorMessage(null)
    const toastId = showToast('Generating mocked event...', 'loading')

    try {
      const result = await apiPost<{EventsGenerated: number; Timestamp: string; MessageTypes: string[]}>('/admin/generate-events', {})
      removeToast(toastId)
      showToast(`✓ Generated ${result.EventsGenerated} mocked event${result.EventsGenerated === 1 ? '' : 's'}`, 'success', 2000)

      // Refresh the dashboard to show new data
      setTimeout(() => void refreshDashboard(), 500)
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Failed to generate events')
      removeToast(toastId)
      showToast('✗ Generation failed', 'error', 3000)
    }
  }

  async function triageAllEvents() {
    setErrorMessage(null)
    setIsTriaging(true)
    const toastId = showToast('Calling Triage Agents...', 'loading')

    try {
      const result = await apiPost<{EventsTriaged: number; AnomaliesCreated: number; AnomaliesAutoResolved: number; ResolutionFallbackUsed?: boolean; ResolutionFallbackReason?: string | null}>('/admin/triage-all-events', {})
      removeToast(toastId)
      showToast(`✓ ${result.EventsTriaged} events triaged, ${result.AnomaliesCreated} anomalies created, ${result.AnomaliesAutoResolved ?? 0} auto-resolved`, 'success', 3000)

      if (result.ResolutionFallbackUsed) {
        setFallbackNotice(result.ResolutionFallbackReason
          || 'The AI agent was not available; the deterministic rules engine handled the resolutions.')
      }

      // Refresh the dashboard to show anomalies
      setTimeout(() => void refreshDashboard(), 500)
    } catch (error) {
      setErrorMessage(error instanceof Error ? error.message : 'Failed to triage events')
      removeToast(toastId)
      showToast('✗ Triage failed', 'error', 3000)
    } finally {
      setIsTriaging(false)
    }
  }

  // Runs the resolution agent for a single anomaly: builds the triage context
  // from the anomaly's own real correlation ID (matching the "Triggered by"
  // card link), calls the resolve endpoint, and records the tool-call chain
  // for that specific anomaly so the UI can show it explicitly later.
  async function resolveOneAnomaly(anomaly: AnomalySummary): Promise<AnomalyResolutionResponse> {
    const partner = dashboard.Partners.find((item) => item.Id === anomaly.PartnerId)
    const event = dashboard.Events.find((item) => item.CorrelationId === anomaly.CorrelationId)

    if (!partner) {
      throw new Error(`No partner found for anomaly "${anomaly.Title}"`)
    }

    addLog(`Resolving "${anomaly.Title}" for ${partner.PartnerName}...`, {
      anomaly: anomaly.Title,
      partner: partner.PartnerName,
      partnerTier: partner.PartnerTier,
      severity: `${anomaly.Severity}/10`,
      status: anomaly.ResolutionStatus,
      sourceSystem: event?.SourceSystem ?? 'unknown',
      timestamp: new Date().toLocaleTimeString()
    })

    const triageResult: EventsTriageResponse = {
      PartnerId: partner.Id,
      CorrelationId: anomaly.CorrelationId,
      Classification: anomaly.AnomalyType || anomaly.Title,
      Severity: anomaly.Severity,
      Remediation: anomaly.Summary,
      AiStatus: 'Success',
      FallbackReason: null,
      NormalizedEvents: []
    }
    const response = await apiPost<AnomalyResolutionResponse>('/anomalies/resolve', {
      AnomalyId: anomaly.Id,
      PartnerId: partner.Id,
      TriageResult: triageResult,
      BusinessContext: {
        PartnerTier: partner.PartnerTier,
        DocumentType: event?.SourceFormat ?? '',
        ExpectedCadence: partner.ExpectedCadence,
        HistoricalSyncPatterns: `Expected ${partner.ExpectedCadence} syncs; last successful sync ${formatUtc(partner.LastSuccessfulSyncUtc)}`,
        LastKnownStatus: partner.IsActive ? 'Active' : 'Inactive',
      },
      OperatorInstructions: 'Use the current working set and record the recommended action.',
    })

    // The provider metadata tells us truthfully whether the LLM agent produced
    // this resolution or the deterministic rules engine did.
    const isDeterministicFallback = response.ProviderName === 'DeterministicRules'
      || (!!response.FallbackReason && response.FallbackReason !== 'None')

    if (isDeterministicFallback) {
      setFallbackNotice(response.FallbackReason && response.FallbackReason !== 'None'
        ? response.FallbackReason
        : 'The AI agent was not available; the deterministic rules engine produced this resolution.')
    }

    addLog(`✓ Resolution complete: ${response.FinalStatus}${isDeterministicFallback ? ' (Fallback)' : ''}`, {
      status: response.FinalStatus,
      partner: partner.PartnerName,
      anomaly: anomaly.Title,
      toolsUsed: response.ToolsInvoked.join(' → '),
      confidence: `${(response.Confidence * 100).toFixed(0)}%`,
      requiresReview: response.EscalationFlag ? 'Yes' : 'No',
      summary: response.ReasoningSummary,
      fallback: isDeterministicFallback ? 'Yes' : 'No',
      timestamp: new Date().toLocaleTimeString()
    })

    setActionState((current) => ({ ...current, Resolution: response }))
    setToolCallsByAnomaly((current) => ({ ...current, [anomaly.Id]: response.ToolCalls ?? [] }))

    return response
  }

  // Invoked from the main toolbar: runs the resolution agent across every
  // still-Open anomaly (mirrors "Triage All Events Agent" — one click drives
  // the whole open workqueue instead of requiring a card to be pre-selected).
  async function runResolve() {
    setErrorMessage(null)

    const openAnomalies = dashboard.Anomalies.filter((a) => a.ResolutionStatus === 'Open')
    if (openAnomalies.length === 0) {
      showToast('No open anomalies to resolve', 'info', 2500)
      return
    }

    setIsResolving(true)
    setWorkflowStep('resolve')
    const toastId = showToast(
      `⏳ Calling Resolution Agent on ${openAnomalies.length} open anomal${openAnomalies.length === 1 ? 'y' : 'ies'}... Please wait`,
      'loading'
    )

    let resolvedCount = 0
    let escalatedCount = 0
    let failedCount = 0

    for (const anomaly of openAnomalies) {
      try {
        const response = await resolveOneAnomaly(anomaly)
        if (response.EscalationFlag) escalatedCount++
        else resolvedCount++
      } catch (error) {
        failedCount++
        addLog(`✗ Resolution failed for anomaly "${anomaly.Title}"`, {
          error: error instanceof Error ? error.message : 'Unknown error',
          timestamp: new Date().toLocaleTimeString()
        })
      }
    }

    removeToast(toastId)

    if (failedCount === 0) {
      showToast(`✓ Resolved ${resolvedCount}, escalated ${escalatedCount}`, 'success', 4000)
    } else {
      setErrorMessage(`${failedCount} anomal${failedCount === 1 ? 'y' : 'ies'} failed to resolve — see Operation Logs`)
      showToast(`⚠️ Resolved ${resolvedCount}, escalated ${escalatedCount}, ${failedCount} failed`, 'warning', 4000)
    }

    // Reflect the new ResolutionStatus on every card immediately instead of
    // waiting for the 2-minute background polling interval.
    await refreshDashboard()
    setIsResolving(false)
  }

  async function loadAuditTrail(anomalyId: string) {
    try {
      const logs = await apiGet<AuditLogEntry[]>(`/operational/anomalies/${anomalyId}/audit-trail`)
      setAuditLogs(logs)
    } catch (error) {
      console.error('Failed to load audit trail:', error)
      setAuditLogs([])
    }
  }

  function openResolutionOutcomeModal(anomalyId: string) {
    setPendingResolutionId(anomalyId)
    setSelectedOutcome('Manual-Resolved')
    setResolutionNotes('')
    setShowOutcomeModal(true)
  }

  async function confirmResolution() {
    if (!pendingResolutionId) return
    setShowOutcomeModal(false)
    await markAnomalyResolved(pendingResolutionId, selectedOutcome)
    setPendingResolutionId(null)
  }

  async function markAnomalyResolved(anomalyId: string, outcome: string = 'Manual-Resolved') {
    try {
      const toastId = showToast('Marking anomaly as resolved...', 'loading')
      await apiPost(`/anomalies/${anomalyId}/mark-resolved`, { outcome })
      removeToast(toastId)
      showToast(`✓ Anomaly marked as ${outcome}`, 'success', 2000)
      await refreshDashboard()
    } catch (error) {
      showToast('✗ Failed to mark resolved', 'error', 3000)
    }
  }

  useEffect(() => {
    localStorage.setItem('activeSection', activeSection)
    // Keep the address bar in sync (replaceState, no history entry / no reload)
    // so the current tab is bookmarkable and linkable via ?section=<Tab>.
    const url = new URL(window.location.href)
    url.searchParams.set('section', activeSection)
    window.history.replaceState(null, '', url)
  }, [activeSection])

  // Let same-origin embedded pages (e.g. the Assignment Parity iframe) jump the
  // app to a specific tab without leaving the app or reloading the page.
  useEffect(() => {
    function handleMessage(event: MessageEvent) {
      if (event.origin !== window.location.origin) return
      const data = event.data as { type?: string; section?: string } | undefined
      if (data?.type === 'navigate-section' && data.section && NAV_SECTIONS.has(data.section)) {
        setActiveSection(data.section)
        setSidebarOpen(false)
        window.scrollTo({ top: 0, behavior: 'smooth' })
      }
    }
    window.addEventListener('message', handleMessage)
    return () => window.removeEventListener('message', handleMessage)
  }, [])

  // Load audit trail when anomaly is selected
  useEffect(() => {
    if (selectedAnomalyId) {
      loadAuditTrail(selectedAnomalyId)
    }
  }, [selectedAnomalyId])

  // When on Agents tab, load recent audit logs — and re-fetch every time the
  // anomaly set changes (triage, resolve, reset) so the tab never shows stale
  // cases that were cleared from the backend.
  useEffect(() => {
    if (activeSection === 'Agents') {
      // Load recent audit logs - try multiple strategies
      const loadRecentLogs = async () => {
        try {
          // Try loading all recent audit logs
          let logs: AuditLogEntry[] = []

          try {
            logs = await apiGet<AuditLogEntry[]>(`/operational/audit-trail?limit=1000`)
          } catch (error) {
            // AnomalySummary does not carry a TriagedEventId, so there is no
            // per-event fallback here; surface the failure and leave the list empty.
            console.error('Failed to load audit trail:', error)
          }

          setAuditLogs(logs.slice(0, 500)) // Take 500 most recent
        } catch (error) {
          console.error('Failed to load recent audit logs:', error)
        }
      }
      loadRecentLogs()
    }
  }, [activeSection, dashboard.Anomalies])

  useEffect(() => {
    void refreshDashboard()
    void loadSystemLogs()
    const dashboardInterval = window.setInterval(() => {
      void refreshDashboard()
      setDashboardCountdown(120)
    }, 120000)
    const logsInterval = window.setInterval(() => {
      void loadSystemLogs()
      setLogsCountdown(5)
    }, 5000)

    return () => {
      window.clearInterval(dashboardInterval)
      window.clearInterval(logsInterval)
    }
  }, [])

  // Countdown timer for auto-refresh displays
  useEffect(() => {
    const countdownInterval = window.setInterval(() => {
      setDashboardCountdown((prev) => (prev > 0 ? prev - 1 : 120))
      setLogsCountdown((prev) => (prev > 0 ? prev - 1 : 5))
    }, 1000)

    return () => window.clearInterval(countdownInterval)
  }, [])


  return (
    <div className="workspace">
      {/* Toast Notifications */}
      <div className="toast-container">
        {toasts.map((toast) => (
          <div key={toast.id} className={`toast toast-${toast.type}`}>
            <span>{toast.message}</span>
          </div>
        ))}
      </div>
      <aside className={`sidebar ${sidebarOpen ? 'open' : ''}`}>
        <div className="brand-block">
          <img className="brand-mark" src={logoUrl} alt="TrueCommerce" />
          <span className="brand-subtitle">Operational workspace</span>
        </div>

        <nav className="nav">
          {navigation.map((item, idx) => {
            const Icon = item.icon
            const isActive = activeSection === item.label
            const showDivider = idx > 0 && item.group && item.group !== navigation[idx - 1].group
            return (
              <div key={item.label}>
                {showDivider && <div className="nav-divider" />}
                <button
                  type="button"
                  className={`nav-item ${isActive ? 'active' : ''} ${item.group ? 'reference' : ''}`}
                  onClick={() => {
                    if (item.label === 'Documentation') {
                      setShowDocumentation(true)
                      setDocSection('overview')
                    } else {
                      setActiveSection(item.label)
                    }
                  }}
                >
                  <Icon size={16} />
                  <span>{item.label}</span>
                  <ChevronRight size={14} />
                </button>
              </div>
            )
          })}
        </nav>

        <div className="sidebar-footer">
          <div className={`status-chip ${loadState}`}>{loadState}</div>
        </div>
      </aside>

      <main className="shell">
        <section className="topbar">
          <button
            type="button"
            className="hamburger-button"
            onClick={() => setSidebarOpen(!sidebarOpen)}
            aria-label="Toggle menu"
          >
            {sidebarOpen ? <X size={24} /> : <Menu size={24} />}
          </button>
          <div>
            <p className="eyebrow">Operational control plane</p>
            <h1>Anomaly Resolution</h1>
          </div>

          <div className="header-stack">
            <div className="header-metrics">
              <div className="header-metric">
                <span>API</span>
                <strong>{dashboard.Health?.Status ?? 'Unknown'}</strong>
              </div>
              <div className="header-metric">
                <span>Partners</span>
                <strong>{dashboard.Partners.length}</strong>
                <small>Refresh in {dashboardCountdown}s</small>
              </div>
              <div className="header-metric">
                <span>Events</span>
                <strong>{dashboard.Events.length}</strong>
                <small>Refresh in {dashboardCountdown}s</small>
              </div>
              <div className="header-metric">
                <span>Anomalies</span>
                <strong>{openCount}</strong>
                <small>Refresh in {dashboardCountdown}s</small>
              </div>
              <div className="header-metric">
                <span>Logs</span>
                <strong>{systemLogs.length}</strong>
                <small>Refresh in {logsCountdown}s</small>
              </div>
              <div className="header-metric">
                <span>Refresh</span>
                <strong>{lastRefreshUtc ? formatUtc(lastRefreshUtc) : 'Pending'}</strong>
                <small>Last update</small>
              </div>
            </div>

            <div className="workflow-sequence">
              <button
                className="sequence-button reset-button"
                type="button"
                onClick={() => void clearData()}
              >
                <Database size={16} />
                Reset Data
              </button>
              <button
                className="sequence-button"
                type="button"
                onClick={() => void generateTestData()}
              >
                <Sparkles size={16} />
                Generate Mocked Event
              </button>
              <button
                className="sequence-button"
                type="button"
                onClick={() => void triageAllEvents()}
                disabled={isTriaging}
                style={{ opacity: isTriaging ? 0.6 : 1, cursor: isTriaging ? 'wait' : 'pointer' }}
              >
                <Layers3 size={16} />
                {isTriaging ? '⏳ Calling Triage Agents Now... Please wait' : 'Triage All Events Agent'}
              </button>
              <button
                className={`sequence-button ${workflowStep === 'resolve' ? 'active' : ''}`}
                type="button"
                onClick={() => void runResolve()}
                disabled={isResolving}
                title={`Runs the resolution agent (plan + tools) against every Open anomaly (${dashboard.Anomalies.filter((a) => a.ResolutionStatus === 'Open').length} currently open)`}
                style={{ opacity: isResolving ? 0.6 : 1, cursor: isResolving ? 'wait' : 'pointer' }}
              >
                <ShieldCheck size={16} />
                {isResolving ? '⏳ Calling Resolution Agents Now... Please wait' : 'Invoke Resolution Agent'}
              </button>
            </div>
          </div>
        </section>


        {activeSection === 'Overview' && (
        <section className="dashboard-container">
          {/* TOP SECTION: OPERATIONAL METRICS */}
          {dashboardStats && (
            <>
            <article className="panel dashboard-stats">
              <div className="panel-heading">
                <h2>
                  <TrendingUp size={18} />
                  Operational Metrics
                </h2>
                <span className="subtle">Real-time workflow statistics</span>
              </div>
              <div className="stats-grid">
                <div className="stat-card">
                  <div className="stat-label">Events</div>
                  <div className="stat-value">{dashboardStats.TotalEvents}</div>
                  <div className="stat-breakdown">
                    <span className="stat-sub">Pending: {dashboardStats.PendingEvents}</span>
                    <span className="stat-sub">Triaged: {dashboardStats.TriagedEvents}</span>
                  </div>
                </div>

                <div className="stat-card">
                  <div className="stat-label">Anomalies</div>
                  <div className="stat-value">{dashboardStats.TotalAnomalies}</div>
                  <div className="stat-breakdown">
                    <span className="stat-sub">Open: {dashboardStats.OpenAnomalies}</span>
                    <span className="stat-sub">Resolved: {dashboardStats.ResolvedAnomalies}</span>
                  </div>
                </div>

                <div className="stat-card">
                  <div className="stat-label">Success Rate</div>
                  <div className="stat-value" style={{ color: dashboardStats.SuccessRatePercent >= 80 ? '#10b981' : '#f59e0b' }}>
                    {dashboardStats.SuccessRatePercent.toFixed(1)}%
                  </div>
                  <div className="stat-breakdown">
                    <span className="stat-sub">Resolved: {dashboardStats.ResolvedAnomalies}</span>
                  </div>
                </div>

                <div className="stat-card">
                  <div className="stat-label">Escalation Rate</div>
                  <div className="stat-value" style={{ color: dashboardStats.EscalationRatePercent >= 30 ? '#ef4444' : '#10b981' }}>
                    {dashboardStats.EscalationRatePercent.toFixed(1)}%
                  </div>
                  <div className="stat-breakdown">
                    <span className="stat-sub">Escalated: {dashboardStats.EscalatedAnomalies}</span>
                  </div>
                </div>

                <div className="stat-card">
                  <div className="stat-label">Avg Resolution</div>
                  <div className="stat-value">{dashboardStats.AverageResolutionTimeMinutes}</div>
                  <div className="stat-breakdown">
                    <span className="stat-sub">minutes</span>
                  </div>
                </div>

                <div className="stat-card">
                  <div className="stat-label">Workflow Flow</div>
                  <div className="stat-flow">
                    {dashboardStats.TotalEvents} Events
                    <span className="flow-arrow">→</span>
                    {dashboardStats.TriagedEvents} Triaged
                    <span className="flow-arrow">→</span>
                    {dashboardStats.TotalAnomalies} Anomalies
                    <span className="flow-arrow">→</span>
                    {dashboardStats.ResolvedAnomalies} Resolved
                  </div>
                </div>
              </div>
            </article>

            {/* Partner Analytics Panel */}
            {dashboardStats && dashboardStats.PartnerBreakdown && dashboardStats.PartnerBreakdown.length > 0 && (
              <article className="panel partner-analytics">
                <div className="panel-heading">
                  <h2>
                    <BookOpen size={18} />
                    Partner Analytics
                  </h2>
                  <span className="subtle">{dashboardStats.PartnerBreakdown.length} partners</span>
                </div>
                <div className="partner-table-container">
                  <table className="partner-table">
                    <thead>
                      <tr>
                        <th>Partner</th>
                        <th>Events</th>
                        <th>Anomalies</th>
                        <th>Resolved</th>
                        <th>Success Rate</th>
                        <th>Avg Time</th>
                      </tr>
                    </thead>
                    <tbody>
                      {dashboardStats.PartnerBreakdown.map((partner) => (
                        <tr key={partner.PartnerId}>
                          <td className="partner-name-cell">{partner.PartnerName}</td>
                          <td>{partner.EventsGenerated}</td>
                          <td>{partner.AnomaliesCreated}</td>
                          <td>{partner.AnomaliesResolved}</td>
                          <td>
                            <span
                              style={{
                                color: partner.SuccessRatePercent >= 80 ? '#10b981' : partner.SuccessRatePercent >= 60 ? '#f59e0b' : '#ef4444'
                              }}
                            >
                              {partner.SuccessRatePercent.toFixed(1)}%
                            </span>
                          </td>
                          <td>{partner.AverageResolutionTimeMinutes}m</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </article>
            )}
            </>
          )}

          {/* BOTTOM SECTION: 2-COLUMN GRID (Anomalies + Partners) */}
          <div className="dashboard-grid">
            {/* LEFT COLUMN: Anomaly Queue */}
            <article className="panel anomaly-queue">
              <div className="panel-heading">
                <h2>
                  <AlertTriangle size={18} />
                  Anomaly Queue
                </h2>
                <span className="subtle">{dashboard.Anomalies.length} total</span>
              </div>
              <div className="anomaly-queue-list">
                {dashboard.Anomalies.length === 0 ? (
                  <p className="log-empty">Load partner events to populate queue</p>
                ) : (
                  dashboard.Anomalies.map((anomaly) => {
                    const partner = dashboard.Partners.find((p) => p.Id === anomaly.PartnerId)
                    const isSelected = selectedAnomalyId === anomaly.Id
                    return (
                      <div
                        key={anomaly.Id}
                        className={`anomaly-queue-item ${isSelected ? 'selected' : ''}`}
                        onClick={() => setSelectedAnomalyId(anomaly.Id)}
                      >
                        <div className="queue-item-header">
                          <span className="partner-name">{partner?.PartnerName || 'Unknown'}</span>
                          <span className={`tier-badge tier-${partner?.PartnerTier?.toLowerCase() || 'unknown'}`}>
                            {partner?.PartnerTier || 'Unknown'}
                          </span>
                        </div>
                        <div className="queue-item-meta">
                          <span className={`severity-indicator severity-${anomaly.Severity}`}>
                            Severity {anomaly.Severity}
                          </span>
                          <span className={`status-badge ${anomaly.ResolutionStatus.toLowerCase()}`}>
                            {anomaly.ResolutionStatus}
                          </span>
                          {anomaly.ResolutionOutcome && (
                            <span style={{ fontSize: '0.7rem', color: '#059669', fontWeight: 600 }}>
                              {anomaly.ResolutionOutcome}
                            </span>
                          )}
                          {anomaly.ResolutionStatus === 'Open' && isSelected && (
                            <button
                              onClick={(e) => {
                                e.stopPropagation()
                                openResolutionOutcomeModal(anomaly.Id)
                              }}
                              style={{
                                marginLeft: 'auto',
                                padding: '0.375rem 0.75rem',
                                fontSize: '0.75rem',
                                background: '#10b981',
                                color: 'white',
                                border: 'none',
                                borderRadius: '0.25rem',
                                cursor: 'pointer'
                              }}
                            >
                              ✓ Resolve
                            </button>
                          )}
                        </div>
                      </div>
                    )
                  })
                )}
              </div>
            </article>

            {/* CENTER COLUMN: Partner Context Panel */}
            <article className="panel partner-context">
              <div className="panel-heading">
                <h2>
                  <Database size={18} />
                  Partner Context
                </h2>
                <span className="subtle">Selected anomaly details</span>
              </div>
              {selectedAnomalyId ? (() => {
                const anomaly = dashboard.Anomalies.find((a) => a.Id === selectedAnomalyId)
                const partner = dashboard.Partners.find((p) => p.Id === anomaly?.PartnerId)
                const relatedEvents = dashboard.Events.filter((e) => e.PartnerId === anomaly?.PartnerId)
                const lastSync = partner?.LastSuccessfulSyncUtc ? new Date(partner.LastSuccessfulSyncUtc) : null
                const nowUtc = new Date()
                const ageMinutes = lastSync ? Math.floor((nowUtc.getTime() - lastSync.getTime()) / 60000) : null

                return (
                  <div className="partner-context-content">
                    <section className="context-section">
                      <h3>Partner Profile</h3>
                      <dl className="context-grid">
                        <div>
                          <dt>Name</dt>
                          <dd className="highlight-text">{partner?.PartnerName || 'N/A'}</dd>
                        </div>
                        <div>
                          <dt>Tier</dt>
                          <dd>
                            <span className={`tier-badge tier-${partner?.PartnerTier?.toLowerCase() || 'unknown'}`}>
                              {partner?.PartnerTier || 'Unknown'}
                            </span>
                          </dd>
                        </div>
                        <div>
                          <dt>Integration Format</dt>
                          <dd>{partner?.SourceSystem || 'N/A'}</dd>
                        </div>
                        <div>
                          <dt>Expected Cadence</dt>
                          <dd>{partner?.ExpectedCadence || 'N/A'}</dd>
                        </div>
                        <div>
                          <dt>Last Successful Sync</dt>
                          <dd>{lastSync ? formatUtc(lastSync.toISOString()) : 'Never'}</dd>
                        </div>
                        <div>
                          <dt>Time Since Last Sync</dt>
                          <dd>{ageMinutes ? `${ageMinutes} minutes ago` : 'N/A'}</dd>
                        </div>
                      </dl>
                    </section>

                    <section className="context-section">
                      <h3>Anomaly Details</h3>
                      <dl className="context-grid">
                        <div>
                          <dt>Title</dt>
                          <dd>{anomaly?.Title || 'N/A'}</dd>
                        </div>
                        <div>
                          <dt>Business Impact</dt>
                          <dd>{anomaly?.Summary || 'N/A'}</dd>
                        </div>
                        <div>
                          <dt>Detected At</dt>
                          <dd>{anomaly?.DetectedAtUtc ? formatUtc(anomaly.DetectedAtUtc) : 'N/A'}</dd>
                        </div>
                        <div>
                          <dt>Status</dt>
                          <dd>
                            <span className={`status-badge ${anomaly?.ResolutionStatus.toLowerCase() || 'unknown'}`}>
                              {anomaly?.ResolutionStatus || 'Unknown'}
                            </span>
                            {anomaly?.ResolutionOutcome && (
                              <span style={{ marginLeft: '0.5rem', fontSize: '0.8rem', color: '#059669', fontWeight: 600 }}>
                                {anomaly.ResolutionOutcome}
                              </span>
                            )}
                          </dd>
                        </div>
                      </dl>
                    </section>

                    {selectedAnomalyId && toolCallsByAnomaly[selectedAnomalyId] && toolCallsByAnomaly[selectedAnomalyId].length > 0 && (
                      <section className="context-section">
                        <h3>Tools Called by Resolution Agent</h3>
                        <div className="tool-chip-row">
                          {toolCallsByAnomaly[selectedAnomalyId].map((call, index) => (
                            <span key={`${call.ToolName}-${index}`} className="tool-chip-wrap">
                              {index > 0 && <span className="tool-chip-arrow">→</span>}
                              <span className={`tool-chip ${call.Status.toLowerCase()}`} title={typeof call.Result?.summary === 'string' ? call.Result.summary : undefined}>
                                {call.ToolName} {call.Status === 'Succeeded' ? '✓' : '✗'}
                              </span>
                            </span>
                          ))}
                        </div>
                      </section>
                    )}

                    {relatedEvents.length > 0 && (
                      <section className="context-section">
                        <h3>Related Events ({relatedEvents.length})</h3>
                        <div className="related-events">
                          {relatedEvents.slice(0, 3).map((event) => (
                            <div key={event.Id} className="event-mini">
                              <span className="event-type">{event.EventType}</span>
                              <span className="event-class">{event.Classification}</span>
                              <span className="event-time">{formatUtc(event.ObservedAtUtc)}</span>
                            </div>
                          ))}
                          {relatedEvents.length > 3 && (
                            <p className="log-empty">+{relatedEvents.length - 3} more events</p>
                          )}
                        </div>
                      </section>
                    )}
                  </div>
                )
              })() : (
                <p className="log-empty">Select an anomaly to view partner context</p>
              )}
            </article>

          </div>
        </section>
        )}

        <section className={`panel ${activeSection === 'Partners' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Partners</h2>
            <span className="subtle">Operational catalog ({dashboard.Partners.length} partners)</span>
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
        </section>

        <section className={`panel ${activeSection === 'Events' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Events</h2>
            <span className="subtle">Latest operational records ({statusFilteredEvents.length} / {dashboard.Events.length})</span>
          </div>

          {/* Status chips: demonstrate the Pending → Triaged lifecycle */}
          <div className="status-chips">
            {(['All', 'Pending', 'Triaged'] as const).map((status) => (
              <button
                type="button"
                key={status}
                className={`status-chip ${eventStatusFilter === status ? 'active' : ''}`}
                onClick={() => { setEventStatusFilter(status); setEventsPage(1) }}
              >
                {status} ({status === 'All' ? filteredEvents.length : filteredEvents.filter((e) => e.Classification === status).length})
              </button>
            ))}
          </div>

          {/* Event Filters */}
          <div className="filter-bar">
            <div className="filter-group">
              <label>Partner</label>
              <input
                type="text"
                placeholder="Filter by partner code"
                value={eventFilters.partner}
                onChange={(e) => handleFilterChange('partner', e.target.value)}
                className="filter-input"
              />
            </div>
            <div className="filter-group">
              <label>Event Type</label>
              <input
                type="text"
                placeholder="Filter by type (PO, Invoice, etc.)"
                value={eventFilters.eventType}
                onChange={(e) => handleFilterChange('eventType', e.target.value)}
                className="filter-input"
              />
            </div>
            <div className="filter-group">
              <label>Correlation ID</label>
              <input
                type="text"
                placeholder="Filter by correlation ID"
                value={eventFilters.correlationId}
                onChange={(e) => handleFilterChange('correlationId', e.target.value)}
                className="filter-input"
              />
            </div>
            {(eventFilters.partner || eventFilters.eventType || eventFilters.correlationId) && (
              <button className="filter-clear-btn" onClick={clearFilters}>
                ✕ Clear Filters
              </button>
            )}
          </div>

          <div className="stack">
            {statusFilteredEvents.length === 0 ? (
              <p className="log-empty">{dashboard.Events.length === 0 ? 'No events' : 'No matching events. Try adjusting filters.'}</p>
            ) : (
              pagedEvents.map((event) => {
              const eventPartner = dashboard.Partners.find((p) => p.Id === event.PartnerId)
              // Same CorrelationId links a RawEvent to the Anomaly it produced (if any) —
              // this is a display-only join; nothing here changes backend state.
              const resultingAnomaly = dashboard.Anomalies.find((a) => a.CorrelationId === event.CorrelationId)
              return (
              <article className="event-card" key={event.Id}>
                <div className="event-header">
                  <div>
                    <strong>{event.EventType}</strong>
                    <span className="event-partner">{eventPartner?.PartnerName || 'Unknown Partner'}</span>
                    <p>{event.NormalizedSummary}</p>
                  </div>
                  <div className="event-header-badges">
                    <span className="pill">{event.Classification}</span>
                    {resultingAnomaly && (
                      <span className={`status-badge ${resultingAnomaly.ResolutionStatus.toLowerCase()}`}>
                        → {resultingAnomaly.ResolutionStatus}
                      </span>
                    )}
                  </div>
                </div>
                <dl className="event-grid">
                  <div>
                    <dt>Partner</dt>
                    <dd>{eventPartner?.PartnerCode || '—'}</dd>
                  </div>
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
                {event.RawPayload && (
                  <details className="payload-details">
                    <summary>View payload</summary>
                    <pre className="payload-pre">{formatPayload(event.RawPayload)}</pre>
                  </details>
                )}
              </article>
              )})
            )}
          </div>
          {renderPager(eventsPage, eventsPageCount, setEventsPage)}
        </section>
        <section className={`panel ${activeSection === 'Anomalies' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>
              Anomalies Workqueue
              <span className="tooltip-icon" title="Detected issues requiring resolution. Click to select and resolve.">
                <HelpCircle size={16} />
              </span>
            </h2>
            <span className="subtle">{openCount} open | {criticalCount} critical</span>
          </div>

          {/* Resolution-status chips: Open → Resolved / Escalated */}
          <div className="status-chips">
            {(['All', 'Open', 'Resolved', 'Escalated'] as const).map((status) => (
              <button
                type="button"
                key={status}
                className={`status-chip ${anomalyStatusFilter === status ? 'active' : ''}`}
                onClick={() => { setAnomalyStatusFilter(status); setAnomaliesPage(1) }}
              >
                {status} ({status === 'All' ? dashboard.Anomalies.length : dashboard.Anomalies.filter((a) => a.ResolutionStatus === status).length})
              </button>
            ))}
          </div>

          <div className="anomalies-grid">
            {filteredAnomalies.length === 0 ? (
              <p className="focus-copy">{dashboard.Anomalies.length === 0 ? 'No anomalies detected. Run Load Partner Events → Classify Event to populate.' : `No ${anomalyStatusFilter.toLowerCase()} anomalies.`}</p>
            ) : (
              pagedAnomalies.map((anomaly) => {
                const partner = dashboard.Partners.find((p) => p.Id === anomaly.PartnerId)
                // Same CorrelationId links this Anomaly back to the RawEvent that triggered
                // it — a display-only join so the operator can see what actually happened,
                // not just the classifier's generic remediation text.
                const sourceEvent = dashboard.Events.find((e) => e.CorrelationId === anomaly.CorrelationId)
                const detectedDate = new Date(anomaly.DetectedAtUtc)
                const nowUtc = new Date()
                const ageMinutes = Math.floor((nowUtc.getTime() - detectedDate.getTime()) / 60000)
                const ageHours = Math.floor(ageMinutes / 60)
                const ageDays = Math.floor(ageHours / 24)
                let ageDisplay = ''
                if (ageDays > 0) ageDisplay = `${ageDays}d ago`
                else if (ageHours > 0) ageDisplay = `${ageHours}h ago`
                else ageDisplay = `${ageMinutes}m ago`

                return (
                  <article
                    key={anomaly.Id}
                    className={`anomaly-card severity-${Math.min(Math.ceil(anomaly.Severity / 3.33), 3)}`}
                  >
                    <div className="anomaly-card-header">
                      <div>
                        <h3 className="partner-title">{partner?.PartnerName || 'Unknown Partner'}</h3>
                        <p className="anomaly-title">{anomaly.Title}</p>
                      </div>
                      <span className={`tier-badge tier-${partner?.PartnerTier?.toLowerCase() || 'unknown'}`}>
                        {partner?.PartnerTier || 'Unknown'}
                      </span>
                    </div>

                    <div className="anomaly-card-content">
                      <span className={`severity-badge severity-${anomaly.Severity}`}>
                        Severity {anomaly.Severity}/10
                      </span>
                      <span className={`status-badge ${anomaly.ResolutionStatus.toLowerCase()}`}>
                        {anomaly.ResolutionStatus}
                      </span>
                      {anomaly.ResolutionOutcome && (
                        <span style={{ fontSize: '0.75rem', color: '#059669', fontWeight: 600, marginLeft: '0.5rem' }}>
                          Solution: {anomaly.ResolutionOutcome}
                        </span>
                      )}
                      <span className="age-badge">{ageDisplay}</span>
                      {anomaly.ResolutionStatus === 'Open' && (
                        <button
                          onClick={() => openResolutionOutcomeModal(anomaly.Id)}
                          style={{
                            padding: '0.375rem 0.75rem',
                            fontSize: '0.75rem',
                            background: '#10b981',
                            color: 'white',
                            border: 'none',
                            borderRadius: '0.25rem',
                            cursor: 'pointer',
                            marginTop: '0.5rem'
                          }}
                        >
                          ✓ Mark Resolved
                        </button>
                      )}
                    </div>

                    {sourceEvent && (
                      <p className="business-impact triggered-by">
                        <strong>Triggered by:</strong> {sourceEvent.EventType} — {sourceEvent.NormalizedSummary}
                      </p>
                    )}
                    <p className="business-impact"><strong>Recommended action:</strong> {anomaly.Summary}</p>

                    {toolCallsByAnomaly[anomaly.Id] && toolCallsByAnomaly[anomaly.Id].length > 0 && (
                      <div className="tool-calls-chain">
                        <strong>Tools called by the resolution agent:</strong>
                        <div className="tool-chip-row">
                          {toolCallsByAnomaly[anomaly.Id].map((call, index) => (
                            <span key={`${call.ToolName}-${index}`} className="tool-chip-wrap">
                              {index > 0 && <span className="tool-chip-arrow">→</span>}
                              <span className={`tool-chip ${call.Status.toLowerCase()}`} title={typeof call.Result?.summary === 'string' ? call.Result.summary : undefined}>
                                {call.ToolName} {call.Status === 'Succeeded' ? '✓' : '✗'}
                              </span>
                            </span>
                          ))}
                        </div>
                      </div>
                    )}

                    <dl className="anomaly-detail-grid">
                      <div>
                        <dt>Type</dt>
                        <dd>{anomaly.AnomalyType || '—'}</dd>
                      </div>
                      <div>
                        <dt>Correlation</dt>
                        <dd>{anomaly.CorrelationId || '—'}</dd>
                      </div>
                      <div>
                        <dt>Detected</dt>
                        <dd>{formatUtc(anomaly.DetectedAtUtc)}</dd>
                      </div>
                      <div>
                        <dt>{anomaly.ResolvedAtUtc ? (anomaly.ResolutionStatus === 'Escalated' ? 'Escalated' : 'Resolved') : 'Status Since'}</dt>
                        <dd>{anomaly.ResolvedAtUtc ? formatUtc(anomaly.ResolvedAtUtc) : ageDisplay}</dd>
                      </div>
                    </dl>
                  </article>
                )
              })
            )}
          </div>
          {renderPager(anomaliesPage, anomaliesPageCount, setAnomaliesPage)}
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

        <section className={`panel ${activeSection === 'Agents' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>
              Agents Activity & Message Log
              <span className="tooltip-icon" title="Complete agent audit trail: all LLM messages sent/received, tool calls, state changes, reasoning">
                <HelpCircle size={16} />
              </span>
            </h2>
            <span className="subtle">Grouped per case: what each button press did, step by step ({auditGroups.length} cases · {filteredAuditLogs.length} steps)</span>
          </div>

          {/* Workflow-stage chips over the audit log */}
          <div className="status-chips">
            {(['All', 'Triage', 'Anomalies', 'Resolution', 'Tools'] as const).map((stage) => {
              const count = stage === 'All'
                ? auditLogs.length
                : stage === 'Triage'
                  ? auditLogs.filter((l) => l.EventType.startsWith('TRIAGE')).length
                  : stage === 'Anomalies'
                    ? auditLogs.filter((l) => l.EventType === 'ANOMALY_CREATED').length
                    : stage === 'Resolution'
                      ? auditLogs.filter((l) => l.EventType.startsWith('RESOLUTION')).length
                      : auditLogs.filter((l) => l.EventType === 'TOOL_INVOCATION').length
              return (
                <button
                  type="button"
                  key={stage}
                  className={`status-chip ${agentLogFilter === stage ? 'active' : ''}`}
                  onClick={() => { setAgentLogFilter(stage); setAgentLogsPage(1) }}
                >
                  {stage} ({count})
                </button>
              )
            })}
          </div>

          {auditLogs.length === 0 ? (
            <div style={{ padding: '24px', textAlign: 'center', color: '#666' }}>
              <p>No agent activities recorded yet. Run the triage and resolve workflow to see agentic activities and complete message log.</p>
            </div>
          ) : auditGroups.length === 0 ? (
            <div style={{ padding: '24px', textAlign: 'center', color: '#666' }}>
              <p>No {agentLogFilter.toLowerCase()} activity recorded yet.</p>
            </div>
          ) : (
            <div className="stack">
              {pagedAuditGroups.map((group) => {
                // Audit entries carry their own PartnerId, so the partner can
                // still be named even if the source event/anomaly were cleared.
                const partner = dashboard.Partners.find((p) => p.Id === (group.event?.PartnerId ?? group.anomaly?.PartnerId ?? group.steps[0]?.PartnerId))
                // Tracks the operator action (triage vs resolution) as we walk
                // the timeline so each phase gets a "triggered by" divider.
                let previousStage: string | null = null
                return (
                  <details className="audit-group" key={group.correlationId}>
                    <summary className="audit-group-summary">
                      <div className="audit-group-title">
                        <strong>{group.event?.EventType ?? group.anomaly?.AnomalyType ?? 'Pipeline'}</strong>
                        <span className="event-partner">{partner?.PartnerName ?? 'Unknown partner'}</span>
                        <p>{group.event?.NormalizedSummary ?? group.anomaly?.Title ?? `Correlation ${group.correlationId}`}</p>
                      </div>
                      <div className="audit-group-meta">
                        {group.anomaly && (
                          <span className={`status-badge ${group.anomaly.ResolutionStatus.toLowerCase()}`}>
                            {group.anomaly.ResolutionStatus}
                          </span>
                        )}
                        <span className="audit-step-count">{group.steps.length} steps</span>
                        <span className="audit-corr">corr {group.correlationId.slice(0, 8)}</span>
                      </div>
                    </summary>
                    <div className="audit-timeline">
                      {group.steps.map((log) => {
                        const stage = auditStage(log)
                        const showTrigger = stage !== previousStage
                        previousStage = stage
                        const step = describeAuditStep(log)
                        // Long multi-step LLM reasoning becomes a wall of text;
                        // clamp the inline summary and keep the full version
                        // inside the per-step expander.
                        const SUMMARY_LIMIT = 220
                        const fullSummary = step.summary ?? ''
                        const summaryTruncated = fullSummary.length > SUMMARY_LIMIT
                        const displaySummary = summaryTruncated ? `${fullSummary.slice(0, SUMMARY_LIMIT).trimEnd()}…` : fullSummary
                        const hasRaw = !!(log.LlmPromptSent || log.LlmResponseReceived || log.ToolInput || log.ToolOutput || summaryTruncated)
                        return (
                          <div className="audit-step-wrap" key={log.Id}>
                            {showTrigger && (
                              <div className={`audit-trigger ${stage.toLowerCase()}`}>
                                ▶ {stage} run — triggered by “{AUDIT_STAGE_TRIGGER[stage]}”
                              </div>
                            )}
                            <div className={`audit-step ${log.Success === false ? 'failed' : ''}`}>
                              <span className="audit-step-time">{formatUtc(log.ExecutedAtUtc)}</span>
                              <div className="audit-step-body">
                                <div className="audit-step-title">{step.icon} {step.title}</div>
                                {displaySummary && <p className="audit-step-summary">{displaySummary}</p>}
                                {hasRaw && (
                                  <details className="audit-raw">
                                    <summary>View full details</summary>
                                    {summaryTruncated && (
                                      <div className="audit-raw-block">
                                        <div className="audit-raw-label reasoning">💭 Full reasoning</div>
                                        <pre>{fullSummary}</pre>
                                      </div>
                                    )}
                                    {log.LlmPromptSent && (
                                      <div className="audit-raw-block">
                                        <div className="audit-raw-label sent">💬 Message sent to LLM</div>
                                        <pre>{log.LlmPromptSent}</pre>
                                      </div>
                                    )}
                                    {log.LlmResponseReceived && (
                                      <div className="audit-raw-block">
                                        <div className="audit-raw-label received">📨 LLM response</div>
                                        <pre>{log.LlmResponseReceived}</pre>
                                      </div>
                                    )}
                                    {log.ToolInput && (
                                      <div className="audit-raw-block">
                                        <div className="audit-raw-label tool-in">📤 Tool input</div>
                                        <pre>{log.ToolInput}</pre>
                                      </div>
                                    )}
                                    {log.ToolOutput && (
                                      <div className="audit-raw-block">
                                        <div className="audit-raw-label tool-out">📥 Tool output</div>
                                        <pre>{log.ToolOutput}</pre>
                                      </div>
                                    )}
                                  </details>
                                )}
                              </div>
                            </div>
                          </div>
                        )
                      })}
                    </div>
                  </details>
                )
              })}
              {renderPager(agentLogsPage, agentLogsPageCount, setAgentLogsPage)}
            </div>
          )}
        </section>

        <section className={`panel ${activeSection === 'Operation Logs' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>
              Operation Logs
              <span className="tooltip-icon" title="Real-time system events: API calls, data operations, errors. Updates every 5 seconds.">
                <HelpCircle size={16} />
              </span>
            </h2>
            <span className="subtle">Live system events ({systemLogs.length} total)</span>
          </div>

          {/* Filter and Pagination Controls */}
          {systemLogs.length > 0 && (
            <div>
              <div style={{ padding: '12px 16px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderBottom: '1px solid #e5e7eb', background: '#f9fafb' }}>
                <button
                  onClick={() => { setShowAllLogs(!showAllLogs); setLogsPage(1) }}
                  style={{
                    padding: '4px 12px',
                    fontSize: '12px',
                    border: `1px solid ${showAllLogs ? '#3b82f6' : '#ddd'}`,
                    background: showAllLogs ? '#dbeafe' : '#fff',
                    borderRadius: '4px',
                    cursor: 'pointer',
                    color: showAllLogs ? '#1e40af' : '#666'
                  }}
                >
                  {showAllLogs ? '✓ Show All Logs' : '⚠️ Errors & Warnings Only'}
                </button>
                <div style={{ display: 'flex', gap: '12px', alignItems: 'center' }}>
                  <label style={{ fontSize: '12px', color: '#666' }}>Items per page:</label>
                  <select
                    value={logsPageSize}
                    onChange={(e) => {
                      setLogsPageSize(Number(e.target.value))
                      setLogsPage(1)
                    }}
                    style={{ padding: '4px 8px', fontSize: '12px', border: '1px solid #ddd', borderRadius: '4px' }}
                  >
                    <option value={5}>5</option>
                    <option value={10}>10</option>
                    <option value={25}>25</option>
                    <option value={50}>50</option>
                  </select>
                </div>
              </div>
              <div style={{ padding: '12px 16px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderBottom: '1px solid #e5e7eb', background: '#f9fafb', fontSize: '12px', color: '#666' }}>
                <div></div>
                <div>
                  Page {logsPage} of {Math.ceil((() => {
                    const filtered = showAllLogs ? systemLogs : systemLogs.filter(l => l.Level === 'Error' || l.Level === 'Warning')
                    return Math.ceil(filtered.length / logsPageSize)
                  })())}
                </div>
                <div style={{ display: 'flex', gap: '8px' }}>
                  <button
                    onClick={() => setLogsPage(Math.max(1, logsPage - 1))}
                    disabled={logsPage === 1}
                    style={{ padding: '4px 8px', fontSize: '12px', cursor: logsPage === 1 ? 'not-allowed' : 'pointer', opacity: logsPage === 1 ? 0.5 : 1 }}
                  >
                    ← Previous
                  </button>
                  <button
                    onClick={() => {
                      const filtered = showAllLogs ? systemLogs : systemLogs.filter(l => l.Level === 'Error' || l.Level === 'Warning')
                      setLogsPage(Math.min(Math.ceil(filtered.length / logsPageSize), logsPage + 1))
                    }}
                    disabled={logsPage >= (() => {
                      const filtered = showAllLogs ? systemLogs : systemLogs.filter(l => l.Level === 'Error' || l.Level === 'Warning')
                      return Math.ceil(filtered.length / logsPageSize)
                    })()}
                    style={{ padding: '4px 8px', fontSize: '12px', cursor: 'pointer' }}
                  >
                    Next →
                  </button>
                </div>
              </div>
            </div>
          )}

          <div className="stack">
            {systemLogs.length === 0 ? (
              <p className="focus-copy">No operational logs available yet.</p>
            ) : (
              (() => {
                const filteredLogs = showAllLogs ? systemLogs : systemLogs.filter(l => l.Level === 'Error' || l.Level === 'Warning')

                if (filteredLogs.length === 0) {
                  return <p className="focus-copy">No errors or warnings found.</p>
                }

                const sortedLogs = [...filteredLogs].reverse()
                const startIdx = (logsPage - 1) * logsPageSize
                const endIdx = startIdx + logsPageSize
                const paginatedLogs = sortedLogs.slice(startIdx, endIdx)

                return paginatedLogs.map((log, idx) => (
                  <article className="event-card" key={idx}>
                    <div className="event-header">
                      <div>
                        <strong>{log.Source}</strong>
                        <p>{log.Message.substring(0, 100)}</p>
                      </div>
                      <span className={`pill ${log.Level === 'Error' ? 'severity-3' : log.Level === 'Warning' ? 'severity-2' : 'severity-1'}`}>{log.Level}</span>
                    </div>
                    <dl className="event-grid">
                      <div>
                        <dt>Timestamp</dt>
                        <dd>{formatUtc(log.TimestampUtc)}</dd>
                      </div>
                      <div>
                        <dt>Full Message</dt>
                        <dd>{log.Message}</dd>
                      </div>
                    </dl>
                  </article>
                ))
              })()
            )}
          </div>
        </section>


        <section className={`panel ${activeSection === 'Resolution Trace' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>
              <Sparkles size={18} />
              Resolution Trace
              <span className="tooltip-icon" title="Step-by-step log of resolution workflow: what happened, when, and outcomes.">
                <HelpCircle size={16} />
              </span>
            </h2>
            <span className="subtle">Agent reasoning and actions ({resolutionLogs.length} steps)</span>
          </div>

          {/* Pagination Controls */}
          {resolutionLogs.length > 0 && (
            <div style={{ padding: '12px 16px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderBottom: '1px solid #e5e7eb', background: '#f9fafb' }}>
              <div style={{ display: 'flex', gap: '12px', alignItems: 'center' }}>
                <label style={{ fontSize: '12px', color: '#666' }}>Items per page:</label>
                <select
                  value={resolutionPageSize}
                  onChange={(e) => {
                    setResolutionPageSize(Number(e.target.value))
                    setResolutionPage(1)
                  }}
                  style={{ padding: '4px 8px', fontSize: '12px', border: '1px solid #ddd', borderRadius: '4px' }}
                >
                  <option value={5}>5</option>
                  <option value={10}>10</option>
                  <option value={20}>20</option>
                  <option value={50}>50</option>
                </select>
              </div>
              <div style={{ fontSize: '12px', color: '#666' }}>
                Page {resolutionPage} of {Math.ceil(resolutionLogs.length / resolutionPageSize)}
              </div>
              <div style={{ display: 'flex', gap: '8px' }}>
                <button
                  onClick={() => setResolutionPage(Math.max(1, resolutionPage - 1))}
                  disabled={resolutionPage === 1}
                  style={{ padding: '4px 8px', fontSize: '12px', cursor: resolutionPage === 1 ? 'not-allowed' : 'pointer', opacity: resolutionPage === 1 ? 0.5 : 1 }}
                >
                  ← Previous
                </button>
                <button
                  onClick={() => setResolutionPage(Math.min(Math.ceil(resolutionLogs.length / resolutionPageSize), resolutionPage + 1))}
                  disabled={resolutionPage >= Math.ceil(resolutionLogs.length / resolutionPageSize)}
                  style={{ padding: '4px 8px', fontSize: '12px', cursor: resolutionPage >= Math.ceil(resolutionLogs.length / resolutionPageSize) ? 'not-allowed' : 'pointer', opacity: resolutionPage >= Math.ceil(resolutionLogs.length / resolutionPageSize) ? 0.5 : 1 }}
                >
                  Next →
                </button>
              </div>
            </div>
          )}

          <div className="resolution-trace">
            {resolutionLogs.length === 0 ? (
              <p className="log-empty">Run resolution workflow to view trace steps</p>
            ) : (
              (() => {
                const startIdx = (resolutionPage - 1) * resolutionPageSize
                const endIdx = startIdx + resolutionPageSize
                const paginatedLogs = resolutionLogs.slice(startIdx, endIdx)

                return paginatedLogs.map((log, idx) => {
                  let logClass = 'log-line'
                  let display: React.ReactNode = log

                  try {
                    const parsed = JSON.parse(log)
                    if (parsed.message) {
                      if (parsed.message.includes('✓')) logClass += ' log-success'
                      else if (parsed.message.includes('✗')) logClass += ' log-error'
                      else if (parsed.message.includes('→')) logClass += ' log-info'

                      display = (
                        <div className="log-entry">
                          <div className="log-header">
                            <span className="step-message">{parsed.message}</span>
                          </div>
                          <div className="log-details">
                            {Object.entries(parsed).map(([key, val]) =>
                              key !== 'message' && key !== 'timestamp' ? (
                                <div key={key} className="log-detail-row">
                                  <span className="log-key">{key}:</span>
                                  <span className="log-value">{String(val)}</span>
                                </div>
                              ) : null
                            )}
                            {parsed.timestamp && (
                              <div className="log-detail-row">
                                <span className="log-key">timestamp:</span>
                                <span className="log-value">{parsed.timestamp}</span>
                              </div>
                            )}
                          </div>
                        </div>
                      )
                    }
                  } catch (e) {
                    if (log.includes('✓')) logClass += ' log-success'
                    else if (log.includes('✗')) logClass += ' log-error'
                    else if (log.includes('→')) logClass += ' log-info'
                  }

                  return (
                    <div key={idx} className={logClass}>{display}</div>
                  )
                })
              })()
            )}
          </div>
        </section>

        <section className={`panel ${activeSection === 'Documentation' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>POC Documentation</h2>
            <span className="subtle">Agentic Anomaly Resolution Platform</span>
          </div>
          <div className="docs-container">
            <article className="docs-section">
              <h3>Overview</h3>
              <p>
                Agentic anomaly resolution platform for B2B integrations. Automatically detects, triages, and resolves integration anomalies using AI-assisted reasoning and operational tool orchestration.
              </p>
              <p><strong>Architecture:</strong> Event → Triage → Anomaly → Resolution → Audit Trail</p>
              <p><strong>Tech Stack:</strong> .NET 10, React 18, SQL Server, Azure OpenAI (with deterministic fallback)</p>
            </article>

            <article className="docs-section">
              <h3>Architecture</h3>
              <div className="docs-grid">
                <div className="docs-card">
                  <h4>Backend</h4>
                  <p>.NET 10 LTS with ASP.NET Core 9 Web API running on port 5000.</p>
                  <p><strong>Tech:</strong> Entity Framework Core 9, Serilog, Azure OpenAI SDK</p>
                </div>
                <div className="docs-card">
                  <h4>Frontend</h4>
                  <p>React 18 with Vite dashboard running on port 5173.</p>
                  <p><strong>Tech:</strong> TypeScript, Lucide icons, CSS Grid</p>
                </div>
                <div className="docs-card">
                  <h4>Database</h4>
                  <p>SQL Server with 8 domain entities and EF Core migrations.</p>
                  <p><strong>Entities:</strong> Partner, RawEvent, CanonicalEvent, TriagedEvent, Anomaly, ResolutionTrace, ToolCallRecord, BroadcasterSettings</p>
                </div>
                <div className="docs-card">
                  <h4>Logging</h4>
                  <p>Serilog with rolling daily files (14-day retention) and real-time SSE streaming to UI.</p>
                  <p><strong>Endpoints:</strong> GET /system/logs (array), GET /system/logs/stream (SSE)</p>
                </div>
              </div>
            </article>

            <article className="docs-section">
              <h3>Core Workflows</h3>
              <div className="workflow-table">
                <div className="workflow-row">
                  <h4>1. Event Triage</h4>
                  <p><strong>Endpoint:</strong> POST /events/triage</p>
                  <p>Raw integration events (EDI, API, file-based) are normalized and classified into anomaly categories using deterministic rules or LLM-assisted reasoning. Severity score (1-10) determines if anomaly is auto-created.</p>
                  <p><strong>Fallback:</strong> Deterministic classification completes in &lt;500ms if LLM unavailable.</p>
                </div>
                <div className="workflow-row">
                  <h4>2. Agentic Resolution</h4>
                  <p><strong>Endpoint:</strong> POST /anomalies/resolve</p>
                  <p>LLM agent orchestrates operational tools (health checks, sync analysis, ticketing, escalation) to gather context and determine resolution path. Fallback to deterministic tool sequences when LLM unavailable.</p>
                  <p><strong>Tools:</strong> check_partner_health, check_sync_history, open_internal_ticket, notify_partner_outreach, escalate_to_operations</p>
                </div>
                <div className="workflow-row">
                  <h4>3. Audit Trail</h4>
                  <p><strong>Endpoints:</strong> GET /operational/triage-history, GET /operational/resolution-history</p>
                  <p>Immutable append-only records capture all triage results and resolution traces with full tool invocation details, reasoning summary, and final status (Resolved/Escalated/RequiresManualReview).</p>
                  <p><strong>No updates:</strong> Records are write-once for compliance and traceability.</p>
                </div>
              </div>
            </article>

            <article className="docs-section">
              <h3>API Endpoints</h3>
              <div className="endpoints-grid">
                <div className="endpoint-card">
                  <strong>GET /health</strong>
                  <p>System health status and API service name.</p>
                </div>
                <div className="endpoint-card">
                  <strong>GET /operational/partners</strong>
                  <p>Active partner catalog (PartnerCode, PartnerTier, SourceSystem, etc.)</p>
                </div>
                <div className="endpoint-card">
                  <strong>GET /operational/anomalies</strong>
                  <p>Current anomaly working set with title, severity, status, detected timestamp.</p>
                </div>
                <div className="endpoint-card">
                  <strong>GET /operational/events</strong>
                  <p>Latest operational records (raw and normalized).</p>
                </div>
                <div className="endpoint-card">
                  <strong>POST /events/triage</strong>
                  <p>Triage a batch of raw events. Returns classification, severity, confidence, anomaly ID if created.</p>
                </div>
                <div className="endpoint-card">
                  <strong>POST /anomalies/resolve</strong>
                  <p>Resolve an anomaly using agentic reasoning. Returns trace ID, tools invoked, final status, reasoning.</p>
                </div>
                <div className="endpoint-card">
                  <strong>GET /operational/triage-history</strong>
                  <p>Queryable triage results with optional partner and classification filters.</p>
                </div>
                <div className="endpoint-card">
                  <strong>GET /operational/resolution-history</strong>
                  <p>Resolution traces with tool call records, agent reasoning, and status history.</p>
                </div>
              </div>
            </article>



            <article className="docs-section">
              <h3>Key Patterns Demonstrated</h3>
              <div className="patterns-grid">
                <div className="pattern-card">
                  <h4>Agentic Reasoning</h4>
                  <p>LLM-based agent orchestrates operational tools and makes deterministic decisions with confidence scoring.</p>
                </div>
                <div className="pattern-card">
                  <h4>Tool Orchestration</h4>
                  <p>Sequential tool invocation with fallback: if one tool fails, agent continues with next tool instead of cascading failure.</p>
                </div>
                <div className="pattern-card">
                  <h4>Graceful Degradation</h4>
                  <p>Deterministic fallback logic activates within 2 seconds when LLM is unavailable or times out. No external dependency cascades to core operations.</p>
                </div>
                <div className="pattern-card">
                  <h4>Immutable Audit Trail</h4>
                  <p>All triage and resolution records are append-only. No updates or deletions after creation enables compliance auditing and root-cause analysis.</p>
                </div>
              </div>
            </article>


            <article className="docs-section">
              <h3>Data Schema & Payloads</h3>
              <div className="schema-section">
                <div className="schema-block">
                  <h4>PartnerProfile (DTO)</h4>
                  <p style={{ fontSize: '11px', color: '#666' }}>Response from GET /operational/partners</p>
                  <pre style={{ fontSize: '11px', overflow: 'auto', maxHeight: '150px', background: '#f5f5f5', padding: '8px' }}>{JSON.stringify({
                    Id: "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
                    PartnerCode: "WMT",
                    PartnerName: "Walmart",
                    PartnerTier: "Tier1",
                    SourceSystem: "EDI",
                    IsActive: true,
                    ExpectedCadence: "Daily",
                    LastSuccessfulSyncUtc: "2026-07-08T15:30:00Z"
                  }, null, 2)}</pre>
                </div>

                <div className="schema-block">
                  <h4>AnomalySummary (DTO)</h4>
                  <p style={{ fontSize: '11px', color: '#666' }}>Response from GET /operational/anomalies</p>
                  <pre style={{ fontSize: '11px', overflow: 'auto', maxHeight: '150px', background: '#f5f5f5', padding: '8px' }}>{JSON.stringify({
                    Id: "00010001-0000-0000-0000-000000000001",
                    PartnerId: "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
                    Title: "Walmart missing daily inventory sync for 12+ hours",
                    Status: "Open",
                    Severity: 9,
                    DetectedAtUtc: "2026-07-08T13:30:00Z",
                    Summary: "No EDI 850 received in expected window"
                  }, null, 2)}</pre>
                </div>

                <div className="schema-block">
                  <h4>EventsTriageResponse (DTO)</h4>
                  <p style={{ fontSize: '11px', color: '#666' }}>Response from POST /events/triage</p>
                  <pre style={{ fontSize: '11px', overflow: 'auto', maxHeight: '150px', background: '#f5f5f5', padding: '8px' }}>{JSON.stringify({
                    PartnerId: "6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01",
                    CorrelationId: "SYNC-20260707-001",
                    Classification: "MissingSync",
                    Severity: 9,
                    Remediation: "Verify EDI connection and retry sync",
                    AiStatus: "Classified",
                    FallbackReason: null
                  }, null, 2)}</pre>
                </div>

                <div className="schema-block">
                  <h4>AnomalyResolutionResponse (DTO)</h4>
                  <p style={{ fontSize: '11px', color: '#666' }}>Response from POST /anomalies/resolve</p>
                  <pre style={{ fontSize: '11px', overflow: 'auto', maxHeight: '150px', background: '#f5f5f5', padding: '8px' }}>{JSON.stringify({
                    TraceId: "trace-00010001-abc123",
                    FinalStatus: "Resolved",
                    ActionsTaken: ["Checked partner health", "Verified sync history"],
                    ToolsInvoked: ["check_partner_health", "check_sync_history"],
                    ReasoningSummary: "Partner is healthy. Sync delay is network-related.",
                    EscalationFlag: false,
                    Confidence: 0.92
                  }, null, 2)}</pre>
                </div>
              </div>
            </article>

            <article className="docs-section">
              <h3>Scope Notes</h3>
              <p>Out-of-scope (Phase 2): Load testing, performance benchmarking, high-volume throughput validation, complex indexing, chaos engineering. System architecture supports these optimizations.</p>
            </article>
          </div>
        </section>

        <section className={`panel ${activeSection === 'API Docs' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>API Docs</h2>
            <span className="subtle">Complete API specification with all endpoints</span>
          </div>
          <div style={{
            height: '1000px',
            background: '#fff',
            borderRadius: '4px',
            border: '1px solid #e5e7eb',
            overflow: 'hidden'
          }}>
            <iframe
              title="API Documentation"
              style={{
                width: '100%',
                height: '100%',
                border: 'none',
                display: 'block',
                background: '#fff'
              }}
              srcDoc={`
                <!DOCTYPE html>
                <html>
                <head>
                  <meta charset="utf-8">
                  <meta name="viewport" content="width=device-width, initial-scale=1">
                  <link href="https://fonts.googleapis.com/css?family=Montserrat:300,400,700|Roboto:300,400,700" rel="stylesheet">
                  <link href="https://cdn.jsdelivr.net/npm/redoc@latest/bundles/redoc.standalone.css" rel="stylesheet">
                  <style>
                    body { margin: 0; padding: 0; }
                    redoc { display: block; }
                  </style>
                </head>
                <body>
                  <redoc spec-url='${API_BASE_URL}/swagger/v1/swagger.json'></redoc>
                  <script src="https://cdn.jsdelivr.net/npm/redoc@latest/bundles/redoc.standalone.js"></script>
                </body>
                </html>
              `}
            />
          </div>
        </section>

        <section className={`panel ${activeSection === 'Assignment Parity' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Assignment Parity</h2>
            <span className="subtle">Every assignment requirement mapped to where it is implemented in this solution</span>
          </div>
          <div style={{
            height: '1000px',
            background: '#fff',
            borderRadius: '4px',
            border: '1px solid #e5e7eb',
            overflow: 'hidden'
          }}>
            <iframe
              title="Assignment Requirements Mapping"
              src="/assignment-mapping.html"
              style={{
                width: '100%',
                height: '100%',
                border: 'none',
                display: 'block',
                background: '#fff'
              }}
            />
          </div>
        </section>

        <section className={`panel ${activeSection === 'Deliverables' ? '' : 'compact-hide'}`}>
          <div className="panel-heading">
            <h2>Deliverables</h2>
            <span className="subtle">The original assignment documents, rendered in-app for review</span>
          </div>
          <div style={{
            height: '1000px',
            background: '#fff',
            borderRadius: '4px',
            border: '1px solid #e5e7eb',
            overflow: 'hidden'
          }}>
            <iframe
              title="Assignment Deliverables"
              src="/assignment-deliverables.html"
              style={{
                width: '100%',
                height: '100%',
                border: 'none',
                display: 'block',
                background: '#fff'
              }}
            />
          </div>
        </section>

      </main>

      {/* Deterministic Fallback Notice */}
      {fallbackNotice && (
        <div className="modal-overlay" onClick={() => setFallbackNotice(null)}>
          <div className="modal-content fallback-modal" onClick={(e) => e.stopPropagation()}>
            <div className="modal-header">
              <h1>⚠️ Deterministic Fallback Used</h1>
              <button type="button" className="modal-close" onClick={() => setFallbackNotice(null)}>✕</button>
            </div>
            <div style={{ padding: '1.25rem 1.5rem' }}>
              <p style={{ margin: 0, color: '#92400e', background: '#fef3c7', border: '1px solid #f59e0b', borderRadius: '0.5rem', padding: '0.75rem 1rem', fontSize: '0.9rem' }}>
                The LLM agent did not produce this resolution — the deterministic rules engine handled it instead.
              </p>
              <p style={{ margin: '1rem 0 0.25rem', fontWeight: 600, fontSize: '0.85rem', color: '#374151' }}>Reason</p>
              <p style={{ margin: 0, fontSize: '0.85rem', color: '#4b5563' }}>{fallbackNotice}</p>
              <p style={{ margin: '1rem 0 0', fontSize: '0.8rem', color: '#6b7280' }}>
                Results are still valid and fully audited, but were produced by rules, not LLM reasoning.
                Check the Foundry endpoint, API key, and network connectivity to restore the agentic path.
              </p>
              <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: '1.25rem' }}>
                <button
                  type="button"
                  onClick={() => setFallbackNotice(null)}
                  style={{ padding: '0.5rem 1.25rem', background: '#3b82f6', color: '#fff', border: 'none', borderRadius: '0.375rem', cursor: 'pointer', fontWeight: 600 }}
                >
                  Understood
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Resolution Outcome Modal */}
      {showOutcomeModal && (
        <div className="modal-overlay" onClick={() => setShowOutcomeModal(false)}>
          <div className="modal-content outcome-modal" onClick={(e) => e.stopPropagation()}>
            <div className="modal-header">
              <h1>Select Resolution Outcome</h1>
              <button
                type="button"
                className="modal-close"
                onClick={() => setShowOutcomeModal(false)}
              >
                ✕
              </button>
            </div>

            <div className="modal-body outcome-body">
              <div className="outcome-options">
                <label className="outcome-option">
                  <input
                    type="radio"
                    value="Manual-Resolved"
                    checked={selectedOutcome === 'Manual-Resolved'}
                    onChange={(e) => setSelectedOutcome(e.target.value as any)}
                  />
                  <div className="option-content">
                    <div className="option-title">Manual-Resolved</div>
                    <div className="option-desc">Operator manually verified and resolved the issue</div>
                  </div>
                </label>

                <label className="outcome-option">
                  <input
                    type="radio"
                    value="Auto-Resolved"
                    checked={selectedOutcome === 'Auto-Resolved'}
                    onChange={(e) => setSelectedOutcome(e.target.value as any)}
                  />
                  <div className="option-content">
                    <div className="option-title">Auto-Resolved</div>
                    <div className="option-desc">Agent successfully resolved the issue automatically</div>
                  </div>
                </label>

                <label className="outcome-option">
                  <input
                    type="radio"
                    value="Escalated"
                    checked={selectedOutcome === 'Escalated'}
                    onChange={(e) => setSelectedOutcome(e.target.value as any)}
                  />
                  <div className="option-content">
                    <div className="option-title">Escalated</div>
                    <div className="option-desc">Issue escalated to operations or partner team</div>
                  </div>
                </label>

                <label className="outcome-option">
                  <input
                    type="radio"
                    value="Deferred"
                    checked={selectedOutcome === 'Deferred'}
                    onChange={(e) => setSelectedOutcome(e.target.value as any)}
                  />
                  <div className="option-content">
                    <div className="option-title">Deferred</div>
                    <div className="option-desc">Issue deferred to a later time or batch processing</div>
                  </div>
                </label>
              </div>

              <div className="outcome-notes">
                <label>Notes (Optional)</label>
                <textarea
                  value={resolutionNotes}
                  onChange={(e) => setResolutionNotes(e.target.value)}
                  placeholder="Add notes about this resolution..."
                  rows={3}
                  className="notes-input"
                />
              </div>

              <div className="outcome-actions">
                <button
                  type="button"
                  className="btn-cancel"
                  onClick={() => setShowOutcomeModal(false)}
                >
                  Cancel
                </button>
                <button
                  type="button"
                  className="btn-confirm"
                  onClick={confirmResolution}
                >
                  Confirm Resolution
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Documentation Modal */}
      {showDocumentation && (
        <div className="modal-overlay" onClick={() => setShowDocumentation(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()}>
            <div className="modal-header">
              <h1>System User Guide</h1>
              <button
                type="button"
                className="modal-close"
                onClick={() => setShowDocumentation(false)}
              >
                ✕
              </button>
            </div>

            <div className="modal-body">
              <div className="doc-nav">
                <button
                  className={`doc-tab ${docSection === 'overview' ? 'active' : ''}`}
                  onClick={() => setDocSection('overview')}
                >
                  Overview
                </button>
                <button
                  className={`doc-tab ${docSection === 'dashboard' ? 'active' : ''}`}
                  onClick={() => setDocSection('dashboard')}
                >
                  Dashboard
                </button>
                <button
                  className={`doc-tab ${docSection === 'features' ? 'active' : ''}`}
                  onClick={() => setDocSection('features')}
                >
                  Features
                </button>
                <button
                  className={`doc-tab ${docSection === 'workflows' ? 'active' : ''}`}
                  onClick={() => setDocSection('workflows')}
                >
                  Workflows
                </button>
                <button
                  className={`doc-tab ${docSection === 'troubleshooting' ? 'active' : ''}`}
                  onClick={() => setDocSection('troubleshooting')}
                >
                  Troubleshooting
                </button>
              </div>

              <div className="doc-content">
                {docSection === 'overview' && (
                  <div>
                    <h2>🎯 System Overview</h2>
                    <p>
                      The <strong>Agentic Anomaly Resolution (AAR)</strong> system monitors B2B partner integration events
                      in real-time, automatically classifies anomalies using AI/LLM, attempts intelligent resolution, and
                      provides operators with actionable insights.
                    </p>
                    <h3>Key Capabilities</h3>
                    <ul>
                      <li>🔄 <strong>Event Lifecycle Management</strong>: Track events from ingestion through resolution</li>
                      <li>🤖 <strong>Intelligent Classification</strong>: LLM-powered event triage and anomaly detection</li>
                      <li>🛠️ <strong>Agentic Resolution</strong>: Automated tool-based resolution attempts</li>
                      <li>📊 <strong>Real-time Metrics</strong>: Dashboard with success rates, escalation tracking</li>
                      <li>👥 <strong>Partner Monitoring</strong>: Multi-partner event and anomaly tracking</li>
                      <li>🔍 <strong>Full Audit Trail</strong>: Resolution traces and tool call records</li>
                    </ul>

                    <h3>Getting Started</h3>
                    <ol>
                      <li>Access the system at http://localhost:5173 (Vite dev) or http://localhost:3000 (Docker)</li>
                      <li>Check API Status in top-right corner (should be Green/Healthy)</li>
                      <li>Click "Generate Mocked Event" — each click creates ONE event, cycling through the scenario catalog (inventory sync, PO, shipment, invoice, EDI 997, connection timeout, auth failure)</li>
                      <li>Click "Triage All Events Agent" to classify it; qualifying events become anomalies and are resolved autonomously by the agent</li>
                      <li>Repeat one event at a time to walk each scenario end to end, watching the Dashboard update in real-time</li>
                    </ol>
                  </div>
                )}

                {docSection === 'dashboard' && (
                  <div>
                    <h2>📊 Dashboard Overview</h2>
                    <p>The Dashboard Stats Panel shows key metrics in six cards:</p>

                    <h3>Core Metrics</h3>
                    <dl>
                      <dt>Total Events</dt>
                      <dd>All B2B integration events received</dd>
                      <dt>Pending Events</dt>
                      <dd>Events not yet triaged by AI</dd>
                      <dt>Triaged Events</dt>
                      <dd>Events classified and analyzed</dd>
                      <dt>Total Anomalies</dt>
                      <dd>All detected integration issues</dd>
                      <dt>Open Anomalies</dt>
                      <dd>Unresolved issues requiring attention</dd>
                      <dt>Resolved Anomalies</dt>
                      <dd>Successfully handled issues</dd>
                    </dl>

                    <h3>Performance Metrics</h3>
                    <dl>
                      <dt>Success Rate %</dt>
                      <dd>(Resolved / Total) × 100 — Higher is better</dd>
                      <dt>Escalation Rate %</dt>
                      <dd>(Escalated / Total) × 100 — Lower is better</dd>
                      <dt>Avg Resolution Time</dt>
                      <dd>Average minutes from detection to resolution</dd>
                    </dl>

                    <h3>Color Coding</h3>
                    <ul>
                      <li>🟢 <strong>Green</strong> = Healthy / Success</li>
                      <li>🟡 <strong>Yellow</strong> = Warning / Degraded</li>
                      <li>🔴 <strong>Red</strong> = Critical / Error</li>
                    </ul>

                    <p><strong>Auto-Refresh:</strong> Dashboard updates every 30 seconds during operations</p>
                  </div>
                )}

                {docSection === 'features' && (
                  <div>
                    <h2>🛠️ Core Features</h2>

                    <h3>1. Event Management (Inbox)</h3>
                    <p>Monitor incoming B2B integration events. Click "Events" in sidebar to view:</p>
                    <ul>
                      <li>Partner name and event type</li>
                      <li>Current status (Pending, Triaged)</li>
                      <li>Received timestamp and event ID</li>
                      <li>Full JSON payload inspection</li>
                    </ul>
                    <p><strong>Actions:</strong> Select an event → Click "Triage Event" to classify with AI</p>

                    <h3>2. Event Triage (AI Classification)</h3>
                    <p>LLM automatically classifies events and detects anomalies:</p>
                    <ul>
                      <li>✓ Generates error category and severity (1-5)</li>
                      <li>✓ Creates remediation hints</li>
                      <li>✓ Provides confidence score</li>
                      <li>✓ Flags problematic events as anomalies</li>
                    </ul>
                    <p><strong>Expected:</strong> Toast notification + Event status changes to "Triaged"</p>

                    <h3>3. Anomaly Management</h3>
                    <p>Track and resolve detected integration issues:</p>
                    <ul>
                      <li>View status: Open, Resolved, Escalated</li>
                      <li>See severity level (1-5)</li>
                      <li>Monitor detection and resolution times</li>
                      <li>View partner context</li>
                    </ul>

                    <h3>4. Manual Resolution</h3>
                    <p>Manually resolve anomalies when needed:</p>
                    <ol>
                      <li>Go to "Anomalies" section</li>
                      <li>Click an anomaly card with "Open" status</li>
                      <li>Click green "Mark Resolved" button</li>
                      <li>Confirm in toast notification</li>
                      <li>Dashboard updates automatically</li>
                    </ol>

                    <h3>5. Agentic Resolution</h3>
                    <p>Agents automatically attempt resolution using tools:</p>
                    <ul>
                      <li>check_partner_health → Monitor partner system status</li>
                      <li>open_internal_ticket → Create operations ticket</li>
                      <li>notify_partner_outreach → Email partner contact</li>
                      <li>escalate_to_operations → Page on-call engineer</li>
                    </ul>
                    <p><strong>View traces:</strong> Click "View Trace" on anomaly to see all agent actions</p>

                    <h3>6. Partner Monitoring</h3>
                    <p>Track partner health and integration activity:</p>
                    <ul>
                      <li>Last sync timestamp</li>
                      <li>Event volume trends</li>
                      <li>Partner tier classification</li>
                      <li>Health status indicators</li>
                    </ul>

                    <h3>What does Partner Tier mean?</h3>
                    <p>Tier is a business-priority label on each partner (visible as the colored badge on Partner, Anomaly, and Resolution cards). It is not a technical setting — it tells the agent how much slack to give a partner before escalating to a human, and it directly changes anomaly behavior:</p>
                    <dl>
                      <dt>Tier1 — strategic / high-value partner</dt>
                      <dd>Adds <code>+2</code> to the calculated severity score and <code>+3%</code> to resolution confidence for any anomaly. Automatically triggers the <code>notify_partner_outreach</code> tool regardless of classification. When the LLM agent reasons about the case, it is explicitly instructed to <em>escalate if uncertain</em> — Tier1 issues are the ones most likely to reach a human reviewer.</dd>
                      <dt>Tier2 — standard partner</dt>
                      <dd>Adds <code>+1</code> to severity and <code>+2%</code> confidence. This is the default assumed tier whenever a request omits the partner's business context.</dd>
                      <dt>Tier3 — lower-priority partner</dt>
                      <dd>No severity or confidence bonus. The agent is instructed it <em>can resolve automatically</em> if the health-check tools come back clean, so Tier3 anomalies are the most likely to auto-resolve without escalation.</dd>
                    </dl>
                    <p>In short: the same failure (e.g. a missed EDI acknowledgement) is scored and handled differently depending on who it happened to — a Tier1 partner's anomaly runs hotter and is escalated faster, while the identical anomaly on a Tier3 partner is more likely to be resolved autonomously.</p>
                  </div>
                )}

                {docSection === 'workflows' && (
                  <div>
                    <h2>🔄 Standard Workflows</h2>

                    <h3>Complete Resolution Workflow</h3>
                    <pre className="workflow-diagram">{`1. Event Arrives
   ↓
2. Operator Reviews / Auto-Triage
   ↓
3. AI Triages Event
   ├→ No Anomaly → Status: "Triaged" ✓
   └→ Anomaly → Appears in Anomalies queue
   ↓
4. Agent Attempts Resolution
   ├→ Success → Resolved ✓
   ├→ Escalation Needed → Escalated
   └→ Unable → Open (Waits for manual)
   ↓
5. Manual Review (if needed)
   ├→ Confirm resolution
   └→ Override with manual action
   ↓
6. Mark Resolved
   ↓
7. Complete - Audit Trail Saved`}</pre>

                    <h3>Example: Processing a PO (850) Event</h3>
                    <pre className="workflow-diagram">{`Step 1: Supplier sends malformed EDI PO
   └→ System receives, validates hash, Status: "Pending"

Step 2: Operator clicks "Triage Event"
   └→ AI analyzes payload, detects "Malformed EDI"
   └→ Severity: 3/5, Creates Anomaly

Step 3: Agent Attempts Resolution
   └→ check_partner_health → Partner API unreachable
   └→ notify_partner_outreach → Email sent to supplier
   └→ Decision: Escalation needed

Step 4: Manual Verification
   └→ Operator reviews agent actions
   └→ Confirms email sent
   └→ Clicks "Mark Resolved"

Step 5: Complete
   └→ Dashboard updated
   └→ Audit trail logged`}</pre>

                    <h3>Quick Tips</h3>
                    <ul>
                      <li>📌 "Generate Mocked Event" creates one event per click, cycling event types — ideal for demoing scenarios one at a time</li>
                      <li>📌 Click "Refresh" button to force dashboard update</li>
                      <li>📌 Check "Operation Logs" for detailed error messages</li>
                      <li>📌 View "Resolution Trace" to debug agent decisions</li>
                    </ul>
                  </div>
                )}

                {docSection === 'troubleshooting' && (
                  <div>
                    <h2>🔧 Troubleshooting Guide</h2>

                    <h3>❌ API Status: Unhealthy</h3>
                    <p><strong>Problem:</strong> Red API status indicator</p>
                    <p><strong>Solutions:</strong></p>
                    <ol>
                      <li>Check if API is running: <code>dotnet run --project src/TrueCommerce.Api</code></li>
                      <li>Verify SQL Server connection is active</li>
                      <li>Click "Operation Logs" to check for errors</li>
                      <li>Restart API and refresh page</li>
                    </ol>

                    <h3>❌ No Events Showing</h3>
                    <p><strong>Problem:</strong> Events queue is empty</p>
                    <p><strong>Solutions:</strong></p>
                    <ol>
                      <li>Click "Generate Mocked Event" (one event per click) to create test data</li>
                      <li>Verify database isn't cleared (check "Operation Logs")</li>
                      <li>Try refreshing the page (Ctrl+R)</li>
                      <li>Check API is running and responding</li>
                    </ol>

                    <h3>❌ Mark Resolved Button Missing</h3>
                    <p><strong>Problem:</strong> Can't resolve an anomaly</p>
                    <p><strong>Causes:</strong></p>
                    <ul>
                      <li>Anomaly is already "Resolved" (button shows for "Open" and "Escalated")</li>
                      <li>UI hasn't loaded properly</li>
                    </ul>
                    <p><strong>Solution:</strong> Refresh page or click different anomaly</p>

                    <h3>❌ AI Triage Not Working</h3>
                    <p><strong>Problem:</strong> "Triage Event" button does nothing</p>
                    <p><strong>Solutions:</strong></p>
                    <ol>
                      <li>Verify LLM/AI service is running</li>
                      <li>Check event has valid JSON payload</li>
                      <li>Refresh page and try again</li>
                      <li>Open DevTools (F12) → Console tab for error messages</li>
                    </ol>

                    <h3>❌ Dashboard Not Updating</h3>
                    <p><strong>Problem:</strong> Stats panel shows stale data</p>
                    <p><strong>Causes:</strong></p>
                    <ul>
                      <li>Network connection lost</li>
                      <li>API crashed</li>
                      <li>Check "Last Refresh" timestamp</li>
                    </ul>
                    <p><strong>Solution:</strong> Click refresh button or restart API</p>

                    <h3>🔍 Debug Tips</h3>
                    <ul>
                      <li><strong>View System Logs:</strong> Click "Operation Logs" in sidebar</li>
                      <li><strong>View Resolution Details:</strong> Click anomaly → "View Trace"</li>
                      <li><strong>Monitor Updates:</strong> Dashboard auto-refreshes every 30 seconds</li>
                      <li><strong>Browser Console:</strong> Press F12 → Console tab for errors</li>
                    </ul>
                  </div>
                )}
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
