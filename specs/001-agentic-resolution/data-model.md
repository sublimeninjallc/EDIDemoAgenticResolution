# Data Model: Agentic Anomaly Resolution Platform

**Date**: 2026-07-08 | **Feature**: 001-agentic-resolution | **Implementation**: EF Core 9 on SQL Server

## Overview

This document defines the 8 core entities, their fields, relationships, and validation rules that persist all triage and resolution operations. The model enforces audit-grade immutability (append-only for triage/resolution records) and supports efficient querying by PartnerId, Classification, Status, and Severity.

**Persistence Layer**: Entity Framework Core 9 with SQL Server 2019+; migrations managed via `dotnet ef migrations` (automatic on Application startup in Program.cs)

---

## Entity Definitions

### 1. Partner

**Purpose**: Master data for B2B integration partners

**Fields**:
- `Id` (Guid, PK): Unique partner identifier
- `PartnerCode` (string, max 50, unique index): External partner code (e.g., "WALMART-001", "AMAZON-EDI")
- `PartnerName` (string, max 200): Display name ("Walmart Inc.", "Amazon Business")
- `PartnerTier` (string, max 20): Classification for severity calculation ("Tier1", "Tier2", "Tier3")
- `SourceSystem` (string, max 100): Integration origin ("EDI Gateway", "REST API", "File Drop")
- `IsActive` (bool): Soft delete flag; inactive partners are filtered from triage
- `CreatedAtUtc` (DateTimeOffset): Initial onboarding timestamp
- `UpdatedAtUtc` (DateTimeOffset): Last sync or metadata update

**Relationships**:
- One Partner → Many RawEvents, CanonicalEvents, TriagedEvents, Anomalies, ResolutionTraces

**Validation**:
- PartnerCode is NOT NULL and UNIQUE (prevents duplicate partner registrations)
- PartnerTier must be one of: {Tier1, Tier2, Tier3} (enforced by domain model or database constraint)
- Immutability: Partner record can be updated (e.g., IsActive flag, tier change) but historical changes are NOT tracked; updates overwrite previous values

**Queries**:
- Get all active partners: `dbContext.Partners.Where(p => p.IsActive).ToList()`
- Get partner by code: `dbContext.Partners.FirstOrDefault(p => p.PartnerCode == code)`

---

### 2. RawEvent

**Purpose**: Unprocessed inbound event from partner system (storage of raw integration signals)

**Fields**:
- `Id` (Guid, PK): Unique event identifier
- `PartnerId` (Guid, FK → Partner): Reference to originating partner
- `EventType` (string, max 50): Classification of raw event ("sync_failed", "validation_error", "delivery_delay", custom)
- `SourceFormat` (string, max 50): Transport/encoding format ("EDI", "REST_API", "FILE_DROP", "DIRECT_API")
- `Details` (string, max 2000): Raw event payload or error message as string (no structured parsing)
- `Timestamp` (DateTimeOffset): Event timestamp from partner system (may be historical/delayed)
- `ReceivedAtUtc` (DateTimeOffset): When event arrived at TrueCommerce system

**Relationships**:
- Many RawEvents → One Partner
- One RawEvent → One CanonicalEvent (via normalization step)

**Validation**:
- PartnerId must reference existing Partner record (FK constraint)
- EventType is NOT NULL (required classification)
- Timestamp should be ≤ ReceivedAtUtc (events shouldn't be dated in future, but allow historical backfill)

**Queries**:
- Recent events for partner: `dbContext.RawEvents.Where(e => e.PartnerId == id && e.ReceivedAtUtc > cutoffTime).ToList()`
- Events by type: `dbContext.RawEvents.Where(e => e.EventType == type).ToList()`

---

### 3. CanonicalEvent

**Purpose**: Normalized representation of a raw event (standardized schema across all source formats)

**Fields**:
- `Id` (Guid, PK): Unique canonical event identifier
- `PartnerId` (Guid, FK → Partner): Reference to originating partner
- `RawEventId` (Guid, FK → RawEvent): Trace back to source raw event
- `EventType` (string, max 50): Normalized event type from raw event
- `NormalizedPayload` (string, max 5000): Structured JSON representation of event (standard schema)
- `NormalizedAtUtc` (DateTimeOffset): When normalization occurred

**Relationships**:
- Many CanonicalEvents → One Partner
- Many CanonicalEvents → One RawEvent (but typically 1-to-1)

**Validation**:
- RawEventId must reference existing RawEvent (FK constraint)
- NormalizedPayload is valid JSON (validated during insert via C# deserialization)

**Queries**:
- Get recent canonical events for partner: `dbContext.CanonicalEvents.Where(e => e.PartnerId == id && e.NormalizedAtUtc > cutoff).OrderByDescending(e => e.NormalizedAtUtc).Take(10).ToList()`

**Note**: CanonicalEvent is primarily for audit trail; most operational logic uses TriagedEvent (classified + scored).

---

### 4. TriagedEvent

**Purpose**: Classified and scored triage result (immutable audit record)

**Fields**:
- `Id` (Guid, PK): Unique triage result identifier
- `PartnerId` (Guid, FK → Partner): Reference to originating partner
- `CorrelationId` (string, max 100): Request correlation ID for tracing (from API client)
- `Classification` (string, max 50): Anomaly category assigned by classifier ("ConnectorTimeout", "DataValidationFailure", "SyncMissing", "AuthenticationFailure", "UnclassifiedError")
- `Severity` (int, range 1-10): Severity score from scorer (higher = more critical)
- `Confidence` (decimal, range 0-1): Confidence in classification (0.85-0.95 for deterministic, 0.70-1.0 for LLM)
- `ProviderName` (string, max 50): Which classifier produced result ("DeterministicRules", "AzureFoundry", "ErrorClassifierLLM")
- `ModelName` (string, max 100): Specific model/version used ("rules-engine", "gpt-54mini", "gpt-4-turbo")
- `CreatedAtUtc` (DateTimeOffset): Triage completion timestamp

**Relationships**:
- Many TriagedEvents → One Partner
- One TriagedEvent → Zero or One Anomaly (may not create anomaly if confidence is low or severity <5)

**Validation**:
- PartnerId must reference existing Partner (FK)
- Classification is NOT NULL and must be in predefined set
- Severity must be between 1 and 10 (enforced by domain model)
- Confidence must be between 0.0 and 1.0 (enforced by domain model)
- CreatedAtUtc must not be null

**Immutability**: TriagedEvent is INSERT-only; no UPDATE or DELETE operations permitted (audit trail)

**Indexes**:
- ON (PartnerId, CreatedAtUtc DESC) for efficient history queries
- ON (Classification) for filtering by category
- ON (Severity DESC) for sorting by severity

**Queries**:
- Recent triages for partner: `dbContext.TriagedEvents.Where(t => t.PartnerId == id).OrderByDescending(t => t.CreatedAtUtc).Take(50).ToList()`
- Triages by classification: `dbContext.TriagedEvents.Where(t => t.Classification == type).ToList()`
- High-severity recent: `dbContext.TriagedEvents.Where(t => t.Severity >= 7 && t.CreatedAtUtc > cutoff).ToList()`

---

### 5. Anomaly

**Purpose**: Business-level anomaly record (represents a problem that may be resolved or escalated)

**Fields**:
- `Id` (Guid, PK): Unique anomaly identifier
- `PartnerId` (Guid, FK → Partner): Reference to affected partner
- `Title` (string, max 200): Human-readable anomaly summary (e.g., "Missing acknowledgement for PO #12345")
- `Status` (string, max 20): Current state of anomaly ("Open", "InProgress", "Resolved", "Escalated", "RequiresManualReview")
- `Severity` (int, range 1-10): Derived from triage result
- `DetectedAtUtc` (DateTimeOffset): When anomaly was first detected (from first triage result)
- `ResolvedAtUtc` (DateTimeOffset, nullable): When anomaly was marked resolved
- `CreatedAtUtc` (DateTimeOffset): Record creation timestamp
- `UpdatedAtUtc` (DateTimeOffset): Last status/metadata update

**Relationships**:
- Many Anomalies → One Partner
- One Anomaly → Many ResolutionTraces (if retried/reattempted)

**Validation**:
- PartnerId must reference existing Partner (FK)
- Status must be one of predefined values: {Open, InProgress, Resolved, Escalated, RequiresManualReview}
- Severity must be 1-10
- ResolvedAtUtc can be NULL (anomaly may not be resolved)
- ResolvedAtUtc should be >= DetectedAtUtc (can't resolve before detection)

**Mutability**: Anomaly status is updatable (changes from Open → InProgress → Resolved/Escalated); UpdatedAtUtc is incremented on each change

**Indexes**:
- ON (PartnerId, Status) for filtering anomalies by partner and status
- ON (Status, DetectedAtUtc DESC) for "all open anomalies sorted by recency"
- ON (Severity DESC) for "highest-severity anomalies"

**Queries**:
- Open anomalies for partner: `dbContext.Anomalies.Where(a => a.PartnerId == id && a.Status == "Open").ToList()`
- All anomalies by status: `dbContext.Anomalies.Where(a => a.Status == "Escalated").OrderByDescending(a => a.DetectedAtUtc).ToList()`

---

### 6. ResolutionTrace

**Purpose**: Complete execution record of one resolution attempt for an anomaly (immutable audit record)

**Fields**:
- `Id` (Guid, PK): Unique resolution trace identifier
- `AnomalyId` (Guid, FK → Anomaly): Reference to anomaly being resolved
- `PartnerId` (Guid, FK → Partner): Denormalized for efficient partitioning
- `FinalStatus` (string, max 20): Outcome of resolution attempt ("Resolved", "Escalated", "RequiresManualReview", "PartiallyResolved")
- `ReasoningSummary` (string, max 2000): Explanation of why agent chose this status and which tools were used
- `ToolsInvoked` (string, max 1000): JSON array of tool names that were called (["check_partner_health", "check_sync_history"])
- `ProviderName` (string, max 50): Which agent produced resolution ("AzureFoundry", "DeterministicResolution")
- `ModelName` (string, max 100): Specific model used (e.g., "gpt-54mini", "rules-engine-v2")
- `Confidence` (decimal, range 0-1): Agent confidence in resolution recommendation
- `EscalationFlag` (bool): Whether escalation was recommended/executed
- `CompletedAtUtc` (DateTimeOffset): When resolution attempt finished

**Relationships**:
- Many ResolutionTraces → One Anomaly (if anomaly is retried/reattempted)
- Many ResolutionTraces → One Partner
- One ResolutionTrace → Many ToolCallRecords (one-to-many relationship)

**Validation**:
- AnomalyId must reference existing Anomaly (FK)
- PartnerId must reference existing Partner (FK)
- FinalStatus must be one of predefined values
- Confidence must be 0.0–1.0
- CompletedAtUtc must not be null

**Immutability**: ResolutionTrace is INSERT-only; records past resolution decisions and cannot be changed (audit trail)

**Indexes**:
- ON (AnomalyId) for fetching resolution history for a specific anomaly
- ON (PartnerId, CompletedAtUtc DESC) for recent resolutions by partner
- ON (FinalStatus) for filtering by outcome

**Queries**:
- Get resolution trace for anomaly: `dbContext.ResolutionTraces.Where(r => r.AnomalyId == id).OrderByDescending(r => r.CompletedAtUtc).FirstOrDefault()`
- All resolutions for partner: `dbContext.ResolutionTraces.Where(r => r.PartnerId == id).OrderByDescending(r => r.CompletedAtUtc).Take(50).ToList()`
- Escalated resolutions: `dbContext.ResolutionTraces.Where(r => r.EscalationFlag).ToList()`

---

### 7. ToolCallRecord

**Purpose**: Individual tool invocation during resolution (immutable audit record of tool execution)

**Fields**:
- `Id` (Guid, PK): Unique tool call record identifier
- `ResolutionTraceId` (Guid, FK → ResolutionTrace): Parent resolution attempt
- `ToolName` (string, max 50): Name of tool invoked ("check_partner_health", "check_sync_history", "open_internal_ticket", "notify_partner_outreach", "escalate_to_operations")
- `Status` (string, max 20): Tool execution result ("success", "timeout", "error", "escalate")
- `RequestPayload` (string, max 5000): JSON request sent to tool
- `ResponseData` (string, max 5000): JSON response from tool (if successful; otherwise null)
- `Message` (string, max 500): Status message or error description
- `ExecutedAtUtc` (DateTimeOffset): When tool was invoked

**Relationships**:
- Many ToolCallRecords → One ResolutionTrace

**Validation**:
- ResolutionTraceId must reference existing ResolutionTrace (FK)
- ToolName must be one of predefined tool names
- Status must be one of: {success, timeout, error, escalate}
- RequestPayload and ResponseData are valid JSON (validated during insert)

**Immutability**: ToolCallRecord is INSERT-only; represents point-in-time tool invocation and cannot be changed (audit trail)

**Indexes**:
- ON (ResolutionTraceId) for fetching all tool calls for a resolution
- ON (ToolName) for analyzing tool performance/success rates

**Queries**:
- All tool calls for resolution: `dbContext.ToolCallRecords.Where(t => t.ResolutionTraceId == id).OrderBy(t => t.ExecutedAtUtc).ToList()`
- Tool success rate: `dbContext.ToolCallRecords.Where(t => t.ToolName == "check_partner_health").GroupBy(t => t.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToList()`

---

### 8. BroadcasterSettings

**Purpose**: Configuration for synthetic event generation (test data / event broadcasting)

**Fields**:
- `Id` (Guid, PK): Unique broadcaster setting identifier
- `PartnerName` (string, max 200): Partner to broadcast events for
- `EventType` (string, max 50): Type of events to generate ("sync_failed", "validation_error", etc.)
- `Cadence` (string, max 50): How often to generate events ("Never", "EveryMinute", "Every5Minutes", "EveryHour", "EveryDay")
- `IsActive` (bool): Whether this broadcaster is currently enabled
- `CreatedAtUtc` (DateTimeOffset): When setting was created
- `UpdatedAtUtc` (DateTimeOffset): When setting was last modified

**Relationships**:
- Zero or One BroadcasterSettings per (PartnerName, EventType) combination (no FK because PartnerName is string, not Guid)

**Validation**:
- PartnerName is NOT NULL
- EventType is NOT NULL
- Cadence must be one of: {Never, EveryMinute, Every5Minutes, EveryHour, EveryDay}
- IsActive is boolean

**Mutability**: BroadcasterSettings can be updated (change cadence, enable/disable)

**Queries**:
- Get active broadcasters: `dbContext.BroadcasterSettings.Where(b => b.IsActive).ToList()`
- Get settings for partner: `dbContext.BroadcasterSettings.Where(b => b.PartnerName == name).ToList()`

---

## Relationship Diagram

```
Partner (1) ──────┬──────→ RawEvent (M)
                  ├──────→ CanonicalEvent (M)
                  ├──────→ TriagedEvent (M)
                  ├──────→ Anomaly (M)
                  └──────→ ResolutionTrace (M)

RawEvent (1) ──────→ CanonicalEvent (1)

Anomaly (1) ──────→ ResolutionTrace (M)

ResolutionTrace (1) ──────→ ToolCallRecord (M)

BroadcasterSettings (0..1) ──per→ (PartnerName, EventType) combination
```

---

## Query Patterns

### Common Queries (Performance Critical)

**1. Get Recent Triages for Partner**
```csharp
var triages = dbContext.TriagedEvents
    .Where(t => t.PartnerId == partnerId)
    .OrderByDescending(t => t.CreatedAtUtc)
    .Take(50)
    .ToList(); // Uses index on (PartnerId, CreatedAtUtc DESC)
```

**2. Get Open Anomalies by Severity**
```csharp
var openAnomalies = dbContext.Anomalies
    .Where(a => a.PartnerId == partnerId && a.Status == "Open")
    .OrderByDescending(a => a.Severity)
    .ToList(); // Uses index on (PartnerId, Status)
```

**3. Get Resolution Trace with Tool Call Records**
```csharp
var trace = dbContext.ResolutionTraces
    .Include(r => r.ToolCallRecords)
    .FirstOrDefault(r => r.AnomalyId == anomalyId); // Eager load tools
```

**4. Get All Escalated Resolutions**
```csharp
var escalated = dbContext.ResolutionTraces
    .Where(r => r.EscalationFlag && r.CompletedAtUtc > cutoffDate)
    .OrderByDescending(r => r.CompletedAtUtc)
    .ToList(); // Uses index on FinalStatus or EscalationFlag
```

---

## Migration Strategy

**Current State**: EF Core migrations created for Issues #35–#45 (Partners, RawEvents, CanonicalEvents, Anomalies tables)

**Phase 1 (This Feature)**: 
- Ensure TriagedEvent, ResolutionTrace, ToolCallRecord, BroadcasterSettings tables exist
- Add indexes for performance-critical queries
- Validate immutability constraints (no UPDATE/DELETE on triage/resolution/tool records)

**Migration Command**:
```bash
cd src/TrueCommerce.Api
dotnet ef migrations add "AddTriageResolutionAuditTables" -o Infrastructure/Migrations
dotnet ef database update
```

---

## Next Steps

- See [contracts/](contracts/) for API endpoint schemas that read/write these entities
- See [quickstart.md](quickstart.md) for example workflows showing entity creation and querying
