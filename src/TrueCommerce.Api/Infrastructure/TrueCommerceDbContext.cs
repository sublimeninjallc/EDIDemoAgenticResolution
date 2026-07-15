using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Domain.Entities;

namespace TrueCommerce.Api.Infrastructure;

public sealed class TrueCommerceDbContext(DbContextOptions<TrueCommerceDbContext> options) : DbContext(options)
{
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<RawEvent> RawEvents => Set<RawEvent>();
    public DbSet<CanonicalEvent> CanonicalEvents => Set<CanonicalEvent>();
    public DbSet<TriagedEvent> TriagedEvents => Set<TriagedEvent>();
    public DbSet<Anomaly> Anomalies => Set<Anomaly>();
    public DbSet<ResolutionTrace> ResolutionTraces => Set<ResolutionTrace>();
    public DbSet<ToolCallRecord> ToolCallRecords => Set<ToolCallRecord>();
    public DbSet<BroadcasterSettings> BroadcasterSettings => Set<BroadcasterSettings>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ============================================================================
        // OPTIMISTIC CONCURRENCY CONFIGURATION
        // Configure row versioning for all entities inheriting from AuditedEntity.
        // This prevents lost updates when multiple requests modify the same entity.
        // ============================================================================
        ConfigureConcurrency<Partner>(modelBuilder);
        ConfigureConcurrency<RawEvent>(modelBuilder);
        ConfigureConcurrency<CanonicalEvent>(modelBuilder);
        ConfigureConcurrency<TriagedEvent>(modelBuilder);
        ConfigureConcurrency<Anomaly>(modelBuilder);
        ConfigureConcurrency<ResolutionTrace>(modelBuilder);
        ConfigureConcurrency<ToolCallRecord>(modelBuilder);
        ConfigureConcurrency<BroadcasterSettings>(modelBuilder);
        ConfigureConcurrency<AuditLog>(modelBuilder);

        modelBuilder.Entity<TriagedEvent>()
            .Property(entity => entity.Confidence)
            .HasPrecision(18, 4);

        // Add unique constraint for Anomaly (PartnerId, CorrelationId)
        // This prevents race conditions during concurrent anomaly creation
        modelBuilder.Entity<Anomaly>()
            .HasIndex(a => new { a.PartnerId, a.CorrelationId })
            .IsUnique();

        // Add indexes for TriagedEvent queries
        modelBuilder.Entity<TriagedEvent>()
            .HasIndex(e => e.PartnerId);

        modelBuilder.Entity<TriagedEvent>()
            .HasIndex(e => e.CorrelationId);

        modelBuilder.Entity<TriagedEvent>()
            .HasIndex(e => e.CreatedAtUtc);

        modelBuilder.Entity<TriagedEvent>()
            .HasIndex(e => new { e.PartnerId, e.CreatedAtUtc });

        modelBuilder.Entity<ResolutionTrace>()
            .Property(entity => entity.Confidence)
            .HasPrecision(18, 4);

        // Add indexes for ResolutionTrace queries
        modelBuilder.Entity<ResolutionTrace>()
            .HasIndex(r => r.AnomalyId);

        modelBuilder.Entity<ResolutionTrace>()
            .HasIndex(r => r.PartnerId);

        modelBuilder.Entity<ResolutionTrace>()
            .HasIndex(r => r.CreatedAtUtc);

        modelBuilder.Entity<ResolutionTrace>()
            .HasIndex(r => new { r.PartnerId, r.CreatedAtUtc });

        // Add index for ToolCallRecord queries
        modelBuilder.Entity<ToolCallRecord>()
            .HasIndex(t => t.ResolutionTraceId);

        // Add indexes for AuditLog queries
        modelBuilder.Entity<AuditLog>()
            .HasIndex(a => a.AnomalyId);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(a => a.TriagedEventId);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(a => a.PartnerId);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(a => a.CorrelationId);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(a => new { a.AnomalyId, a.ExecutedAtUtc });

        modelBuilder.Entity<AuditLog>()
            .HasIndex(a => a.CreatedAtUtc);

        modelBuilder.Entity<Partner>().HasData(
            new Partner
            {
                Id = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                PartnerCode = "TP1001",
                PartnerName = "Walmart",
                PartnerTier = "Tier1",
                SourceSystem = "EDI Gateway",
                IsActive = true,
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-06T13:00:00Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-06T13:00:00Z")
            },
            new Partner
            {
                Id = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
                PartnerCode = "TP2002",
                PartnerName = "Amazon",
                PartnerTier = "Tier2",
                SourceSystem = "ERP Connector",
                IsActive = true,
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-06T13:00:00Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-06T13:00:00Z")
            });

        modelBuilder.Entity<RawEvent>().HasData(
            new RawEvent
            {
                Id = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE001"),
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                CorrelationId = "SYNC-20260707-001",
                SourceSystem = "EDI Gateway",
                SourceFormat = "X12",
                EventType = "997Missing",
                ExternalReference = "PO-10492",
                ObservedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:00Z"),
                ReceivedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:10Z"),
                PayloadJson = "ISA*00*...",
                PayloadHash = "F5F3E1D9EFC84C5A87E1B5B2F4BE3F01",
                CanonicalEventId = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE101"),
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:10Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:10Z")
            },
            new RawEvent
            {
                Id = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E002"),
                PartnerId = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
                CorrelationId = "SYNC-20260707-002",
                SourceSystem = "ERP Connector",
                SourceFormat = "JSON",
                EventType = "Timeout",
                ExternalReference = "INV-5512",
                ObservedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:00Z"),
                ReceivedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:05Z"),
                PayloadJson = "{ \"status\": \"timeout\" }",
                PayloadHash = "79F5E8A1F5A84F4DB0DD5E0B3A6A4C02",
                CanonicalEventId = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E102"),
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:05Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:05Z")
            });

        modelBuilder.Entity<CanonicalEvent>().HasData(
            new CanonicalEvent
            {
                Id = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE101"),
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                RawEventId = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE001"),
                CorrelationId = "SYNC-20260707-001",
                SourceSystem = "EDI Gateway",
                SourceFormat = "X12",
                EventType = "997Missing",
                DocumentType = "X12-997",
                NormalizedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:15Z"),
                NormalizedPayloadJson = "{ \"DocumentType\": \"X12-997\" }",
                NormalizedSummary = "Expected 997 acknowledgement not observed within SLA window.",
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:15Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:15Z")
            },
            new CanonicalEvent
            {
                Id = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E102"),
                PartnerId = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
                RawEventId = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E002"),
                CorrelationId = "SYNC-20260707-002",
                SourceSystem = "ERP Connector",
                SourceFormat = "JSON",
                EventType = "Timeout",
                DocumentType = "Invoice",
                NormalizedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:08Z"),
                NormalizedPayloadJson = "{ \"DocumentType\": \"Invoice\" }",
                NormalizedSummary = "Outbound invoice sync retried after connector timeout.",
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:08Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:08Z")
            });

        modelBuilder.Entity<TriagedEvent>().HasData(
            new TriagedEvent
            {
                Id = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE201"),
                CanonicalEventId = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE101"),
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                CorrelationId = "SYNC-20260707-001",
                ErrorCategory = "MissingAcknowledgement",
                Severity = 4,
                RemediationHint = "Check partner acknowledgements and gateway delivery status.",
                FallbackUsed = false,
                ModelName = "gpt-5.4-mini",
                ModelVersion = "2026-03-17",
                Confidence = 0.94m,
                Summary = "Acknowledgement is absent beyond SLA window.",
                EvidenceJson = "{ \"EventType\": \"997Missing\" }",
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:20Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:20Z")
            },
            new TriagedEvent
            {
                Id = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E201"),
                CanonicalEventId = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E102"),
                PartnerId = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
                CorrelationId = "SYNC-20260707-002",
                ErrorCategory = "ConnectorTimeout",
                Severity = 3,
                RemediationHint = "Retry the connector and inspect source system health.",
                FallbackUsed = false,
                ModelName = "gpt-5.4-mini",
                ModelVersion = "2026-03-17",
                Confidence = 0.89m,
                Summary = "Connector timeout interrupted invoice flow.",
                EvidenceJson = "{ \"EventType\": \"Timeout\" }",
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:10Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:10Z")
            });

        modelBuilder.Entity<Anomaly>().HasData(
            new Anomaly
            {
                Id = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102"),
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                TriagedEventId = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE201"),
                CorrelationId = "SYNC-20260707-001",
                AnomalyType = "MissingAcknowledgement",
                Title = "Missing acknowledgement",
                Description = "EDI 850 received but expected EDI 997 acknowledgement is missing.",
                Severity = 4,
                Status = "Open",
                DetectedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:00Z"),
                LastObservedAtUtc = DateTimeOffset.Parse("2026-07-07T14:05:00Z"),
                TargetDueAtUtc = DateTimeOffset.Parse("2026-07-07T14:30:00Z"),
                CurrentResolutionTraceId = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D202"),
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:00:00Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:05:00Z")
            },
            new Anomaly
            {
                Id = Guid.Parse("A5AE4C07-90F3-4710-AC70-70FE713A8D03"),
                PartnerId = Guid.Parse("28C14B9B-3C5E-4B6D-8D91-6A9A9F90B8EF"),
                TriagedEventId = Guid.Parse("F8D4A6E2-7F21-4F1F-BF89-AEAC11B0E201"),
                CorrelationId = "SYNC-20260707-002",
                AnomalyType = "ConnectorTimeout",
                Title = "Connector timeout",
                Description = "ERP connector reported repeated timeout during outbound invoice update.",
                Severity = 3,
                Status = "Investigating",
                DetectedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:00Z"),
                LastObservedAtUtc = DateTimeOffset.Parse("2026-07-07T14:06:00Z"),
                TargetDueAtUtc = DateTimeOffset.Parse("2026-07-07T15:00:00Z"),
                CurrentResolutionTraceId = null,
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:02:00Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:06:00Z")
            });

        modelBuilder.Entity<ResolutionTrace>().HasData(
            new ResolutionTrace
            {
                Id = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D202"),
                AnomalyId = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102"),
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                ResolutionState = "Escalated",
                RecommendedAction = "Check acknowledgements and gateway delivery status.",
                EscalationDecision = "Human review required",
                Confidence = 0.91m,
                TraceSummary = "Operational context indicated downstream delivery risk.",
                ModelName = "gpt-5.4-mini",
                ModelVersion = "2026-03-17",
                StartedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:00Z"),
                CompletedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:30Z"),
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:30Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:30Z")
            });

        modelBuilder.Entity<ToolCallRecord>().HasData(
            new ToolCallRecord
            {
                Id = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D302"),
                ResolutionTraceId = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D202"),
                ToolName = "check_partner_health",
                ToolAction = "Read",
                RequestJson = "{ \"PartnerId\": \"6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01\" }",
                ResponseJson = "{ \"Status\": \"Degraded\" }",
                Succeeded = true,
                StartedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:03Z"),
                CompletedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:05Z"),
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:05Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T14:10:05Z")
            });

        modelBuilder.Entity<BroadcasterSettings>().HasData(
            new BroadcasterSettings
            {
                Id = Guid.Parse("E45E1C36-48CB-4F5D-85B7-A9A0413A0B01"),
                IsEnabled = false,
                IntervalSeconds = 30,
                LastRunAtUtc = null,
                NextRunAtUtc = null,
                ScenarioName = "Operational event broadcaster",
                CreatedAtUtc = DateTimeOffset.Parse("2026-07-07T13:55:00Z"),
                UpdatedAtUtc = DateTimeOffset.Parse("2026-07-07T13:55:00Z")
            });
    }

    /// <summary>
    /// Configures optimistic concurrency control for an entity type.
    /// Marks the RowVersion property as a concurrency token.
    /// </summary>
    private static void ConfigureConcurrency<TEntity>(ModelBuilder modelBuilder)
        where TEntity : AuditedEntity
    {
        modelBuilder.Entity<TEntity>()
            .Property(e => e.RowVersion)
            .IsRowVersion();
    }
}
