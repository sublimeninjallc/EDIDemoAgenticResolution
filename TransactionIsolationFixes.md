# Transaction Isolation Fixes for TrueCommerce

This document contains the complete implementation of transaction isolation improvements for Entity Framework Core.

## Overview

The fixes implement:
1. **Explicit Transaction Management** - Wrap critical operations in database transactions
2. **Optimistic Concurrency with Row Versioning** - Add xmin column (PostgreSQL) or rowversion (SQL Server)
3. **Proper SaveChangesAsync Usage** - Handle ConcurrencyException and implement retry logic

---

## Files to Update

### 1. Domain/Entities/Entities.cs - Add RowVersion Property

Add concurrency token to the base AuditedEntity class:

```csharp
namespace TrueCommerce.Api.Domain.Entities;

public abstract class AuditedEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    
    /// <summary>
    /// Optimistic concurrency control token. Updated automatically by database on each change.
    /// Used to detect and prevent lost updates in concurrent scenarios.
    /// </summary>
    [Timestamp]
    public byte[]? RowVersion { get; set; }
}

// ... rest of entities remain unchanged
```

---

### 2. Infrastructure/TrueCommerceDbContext.cs - Configure Row Versioning

Update the DbContext to configure the timestamp/rowversion for all entities:

```csharp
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

        // ============================================================================
        // ENTITY-SPECIFIC CONFIGURATION
        // ============================================================================
        
        modelBuilder.Entity<TriagedEvent>()
            .Property(entity => entity.Confidence)
            .HasPrecision(18, 4);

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

        // ============================================================================
        // SEED DATA
        // ============================================================================
        SeedPartners(modelBuilder);
        SeedRawEvents(modelBuilder);
        SeedCanonicalEvents(modelBuilder);
        SeedTriagedEvents(modelBuilder);
        SeedAnomalies(modelBuilder);
        SeedResolutionTraces(modelBuilder);
        SeedToolCallRecords(modelBuilder);
        SeedBroadcasterSettings(modelBuilder);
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

    private static void SeedPartners(ModelBuilder modelBuilder)
    {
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
    }

    private static void SeedRawEvents(ModelBuilder modelBuilder)
    {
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
    }

    private static void SeedCanonicalEvents(ModelBuilder modelBuilder)
    {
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
    }

    private static void SeedTriagedEvents(ModelBuilder modelBuilder)
    {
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
    }

    private static void SeedAnomalies(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Anomaly>().HasData(
            new Anomaly
            {
                Id = Guid.Parse("93F1D7D4-9B84-4B0B-B7DA-7FBCB0A7D102"),
                PartnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01"),
                TriagedEventId = Guid.Parse("D3B9E97F-0DF5-4C08-8A83-6CB42E3AE201"),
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
    }

    private static void SeedResolutionTraces(ModelBuilder modelBuilder)
    {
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
    }

    private static void SeedToolCallRecords(ModelBuilder modelBuilder)
    {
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
    }

    private static void SeedBroadcasterSettings(ModelBuilder modelBuilder)
    {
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
}
```

---

### 3. Infrastructure/DbContextTransactionExtensions.cs - NEW FILE

Create an extension method for safe transaction management:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace TrueCommerce.Api.Infrastructure;

/// <summary>
/// Extension methods for DbContext to manage transactions safely with proper isolation levels.
/// </summary>
public static class DbContextTransactionExtensions
{
    /// <summary>
    /// Executes an operation within a database transaction with automatic rollback on exception.
    /// </summary>
    /// <param name="dbContext">The database context</param>
    /// <param name="operation">The async operation to execute</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The result of the operation</returns>
    /// <exception cref="InvalidOperationException">If the operation fails after rollback</exception>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this TrueCommerceDbContext dbContext,
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteInTransactionAsync(
            dbContext,
            operation,
            System.Data.IsolationLevel.ReadCommitted,
            cancellationToken);
    }

    /// <summary>
    /// Executes an operation within a database transaction with specified isolation level.
    /// </summary>
    /// <param name="dbContext">The database context</param>
    /// <param name="operation">The async operation to execute</param>
    /// <param name="isolationLevel">The transaction isolation level</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The result of the operation</returns>
    public static async Task<T> ExecuteInTransactionAsync<T>(
        this TrueCommerceDbContext dbContext,
        Func<Task<T>> operation,
        System.Data.IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        IDbContextTransaction? transaction = null;
        try
        {
            transaction = await dbContext.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction?.RollbackAsync(cancellationToken)!;
            throw new InvalidOperationException(
                "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry.",
                ex);
        }
        catch (Exception ex)
        {
            await transaction?.RollbackAsync(cancellationToken)!;
            throw new InvalidOperationException(
                $"An error occurred during transaction execution: {ex.Message}",
                ex);
        }
        finally
        {
            await transaction?.DisposeAsync()!;
        }
    }

    /// <summary>
    /// Executes an operation within a transaction without returning a value.
    /// </summary>
    public static async Task ExecuteInTransactionAsync(
        this TrueCommerceDbContext dbContext,
        Func<Task> operation,
        CancellationToken cancellationToken = default)
    {
        await ExecuteInTransactionAsync(
            dbContext,
            operation,
            System.Data.IsolationLevel.ReadCommitted,
            cancellationToken);
    }

    /// <summary>
    /// Executes an operation within a transaction with specified isolation level (no return value).
    /// </summary>
    public static async Task ExecuteInTransactionAsync(
        this TrueCommerceDbContext dbContext,
        Func<Task> operation,
        System.Data.IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        IDbContextTransaction? transaction = null;
        try
        {
            transaction = await dbContext.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
            await operation();
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction?.RollbackAsync(cancellationToken)!;
            throw new InvalidOperationException(
                "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry.",
                ex);
        }
        catch (Exception ex)
        {
            await transaction?.RollbackAsync(cancellationToken)!;
            throw new InvalidOperationException(
                $"An error occurred during transaction execution: {ex.Message}",
                ex);
        }
        finally
        {
            await transaction?.DisposeAsync()!;
        }
    }
}
```

---

### 4. Application/Services/AnomalyResolutionService.cs - UPDATED

Add transaction handling and concurrency exception handling:

```csharp
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Tools;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Resilience;

namespace TrueCommerce.Api.Application.Services;

public sealed class AnomalyResolutionService(
    IResolutionAgentProvider agentProvider,
    IOperationalToolRegistry toolRegistry,
    TrueCommerceDbContext dbContext,
    RetryPolicy retryPolicy,
    PersistenceFailureHandler persistenceHandler,
    IAuditLogService auditLogService) : IAnomalyResolutionService
{
    public async Task<AnomalyResolutionResponse> ResolveAsync(AnomalyResolutionRequest request, CancellationToken cancellationToken = default)
    {
        // Load anomaly from database, or create if doesn't exist
        var anomaly = await dbContext.Anomalies
            .FirstOrDefaultAsync(a => a.Id == request.AnomalyId, cancellationToken);

        if (anomaly == null)
        {
            // Auto-create anomaly if it doesn't exist (handles direct resolution requests)
            anomaly = new Anomaly
            {
                Id = request.AnomalyId,
                PartnerId = request.PartnerId,
                Title = $"{request.TriageResult.Classification}: Auto-created for resolution",
                Status = "Open",
                Severity = request.TriageResult.Severity,
                DetectedAtUtc = DateTimeOffset.UtcNow,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            dbContext.Anomalies.Add(anomaly);
        }

        // Load partner from database
        var partner = await dbContext.Partners
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the database.");

        var partnerTier = Enum.TryParse<PartnerTier>(request.BusinessContext.PartnerTier, ignoreCase: true, out var parsedTier)
            ? parsedTier
            : Enum.TryParse<PartnerTier>(partner.PartnerTier, ignoreCase: true, out parsedTier)
                ? parsedTier
                : PartnerTier.Tier3;

        var toolContext = new OperationalToolContext
        {
            PartnerId = partner.Id,
            AnomalyId = anomaly.Id,
            CorrelationId = request.TriageResult.CorrelationId,
            PartnerName = partner.PartnerName,
            PartnerTier = partnerTier,
            ErrorCategory = Enum.TryParse<ErrorCategory>(request.TriageResult.Classification, ignoreCase: true, out var parsedCategory)
                ? parsedCategory
                : ErrorCategory.Unknown,
            Severity = request.TriageResult.Severity,
            DocumentType = request.BusinessContext.DocumentType,
            ExpectedCadence = request.BusinessContext.ExpectedCadence
        };

        // Log resolution planning
        var planPromptJson = System.Text.Json.JsonSerializer.Serialize(new { anomaly.Title, partner.PartnerName, toolContext.PartnerTier, toolContext.Severity });
        var plan = await agentProvider.CreatePlanAsync(toolContext, cancellationToken).ConfigureAwait(false);
        var planResponseJson = System.Text.Json.JsonSerializer.Serialize(new { plan.ToolNames, plan.Summary, plan.FinalStatus, plan.Escalate });

        await auditLogService.LogLlmInteractionAsync(
            anomalyId: anomaly.Id,
            triagedEventId: null,
            partnerId: partner.Id,
            correlationId: request.TriageResult.CorrelationId,
            eventType: "RESOLUTION_PLANNING",
            promptSent: planPromptJson,
            responsereceived: planResponseJson,
            reasoning: plan.Summary,
            success: true,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        var toolResults = new List<OperationalToolResult>(plan.ToolNames.Count);
        foreach (var toolName in plan.ToolNames)
        {
            var toolResult = await toolRegistry.ExecuteAsync(toolName, toolContext, cancellationToken).ConfigureAwait(false);
            toolResults.Add(toolResult);

            // Log tool invocation
            await auditLogService.LogToolInvocationAsync(
                anomalyId: anomaly.Id,
                triagedEventId: null,
                partnerId: partner.Id,
                correlationId: request.TriageResult.CorrelationId,
                toolName: toolName,
                toolInput: System.Text.Json.JsonSerializer.Serialize(new { toolContext.PartnerId, toolContext.AnomalyId, toolContext.PartnerName }),
                toolOutput: toolResult.Summary,
                success: toolResult.Status == ToolStatus.Succeeded,
                errorMessage: toolResult.Status == ToolStatus.Succeeded ? null : $"Tool failed: {toolResult.Summary}",
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        var actionsTaken = toolResults.Select(result => result.Summary).ToList();
        var toolsInvoked = toolResults.Select(result => result.ToolName).ToList();
        var startedAtUtc = DateTimeOffset.UtcNow;
        var completedAtUtc = startedAtUtc.AddSeconds(Math.Max(toolResults.Count, 1));
        var traceId = Guid.NewGuid();

        var trace = new ResolutionTrace
        {
            Id = traceId,
            AnomalyId = anomaly.Id,
            PartnerId = partner.Id,
            ResolutionState = plan.FinalStatus.ToString(),
            RecommendedAction = actionsTaken.FirstOrDefault() ?? plan.Summary,
            EscalationDecision = plan.Escalate ? "Human review required" : "Automated resolution accepted",
            Confidence = plan.Confidence,
            TraceSummary = plan.Summary,
            ModelName = plan.ProviderMetadata.ModelName,
            ModelVersion = plan.ProviderMetadata.ModelVersion,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            CreatedAtUtc = completedAtUtc,
            UpdatedAtUtc = completedAtUtc
        };

        dbContext.ResolutionTraces.Add(trace);

        for (var index = 0; index < toolResults.Count; index++)
        {
            var toolResult = toolResults[index];
            var toolStartedAtUtc = startedAtUtc.AddSeconds(index);
            var toolCompletedAtUtc = toolStartedAtUtc.AddSeconds(1);

            dbContext.ToolCallRecords.Add(new ToolCallRecord
            {
                Id = Guid.NewGuid(),
                ResolutionTraceId = traceId,
                ToolName = toolResult.ToolName,
                ToolAction = "Execute",
                RequestJson = System.Text.Json.JsonSerializer.Serialize(toolContext),
                ResponseJson = System.Text.Json.JsonSerializer.Serialize(toolResult),
                Succeeded = toolResult.Status == ToolStatus.Succeeded,
                StartedAtUtc = toolStartedAtUtc,
                CompletedAtUtc = toolCompletedAtUtc,
                CreatedAtUtc = toolCompletedAtUtc,
                UpdatedAtUtc = toolCompletedAtUtc
            });
        }

        // Reuse tracked instance from dbContext instead of re-fetching
        anomaly.CurrentResolutionTraceId = traceId;
        var newStatus = plan.Escalate ? "Escalated" : "Resolved";
        anomaly.ResolutionStatus = newStatus;
        anomaly.ResolutionOutcome = plan.FinalStatus.ToString();
        anomaly.ResolvedAtUtc = completedAtUtc;
        anomaly.UpdatedAtUtc = completedAtUtc;

        // Log resolution state change
        await auditLogService.LogStateChangeAsync(
            anomalyId: anomaly.Id,
            triagedEventId: null,
            partnerId: partner.Id,
            correlationId: request.TriageResult.CorrelationId,
            eventType: "RESOLUTION_STATE_CHANGE",
            initialState: "Open",
            finalState: newStatus,
            reasoning: $"{plan.Summary}. Confidence: {plan.Confidence:P}. Escalation: {(plan.Escalate ? "Required" : "Not required")}",
            success: true,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        // ============================================================================
        // TRANSACTION MANAGEMENT: Wrap all database changes in an explicit transaction
        // This ensures that ResolutionTrace, ToolCallRecords, and Anomaly updates are
        // all saved atomically, or all rolled back if any single operation fails.
        // ============================================================================
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                async () => await dbContext.ExecuteInTransactionAsync(
                    async () => await dbContext.SaveChangesAsync(cancellationToken),
                    System.Data.IsolationLevel.ReadCommitted,
                    cancellationToken),
                "SaveResolutionTraceWithTransaction",
                cancellationToken),
            "SaveResolutionTraceWithTransaction",
            "ResolutionTrace");

        return new AnomalyResolutionResponse
        {
            TraceId = traceId,
            FinalStatus = plan.FinalStatus.ToString(),
            ActionsTaken = actionsTaken,
            ToolsInvoked = toolsInvoked,
            ReasoningSummary = plan.Summary,
            EscalationFlag = plan.Escalate,
            Confidence = plan.Confidence,
            ProviderName = plan.ProviderMetadata.ProviderName,
            ModelName = plan.ProviderMetadata.ModelName,
            ModelVersion = plan.ProviderMetadata.ModelVersion,
            PromptVersion = plan.ProviderMetadata.PromptVersion,
            FallbackReason = plan.ProviderMetadata.FallbackReason
        };
    }
}
```

---

### 5. Application/Services/EventsTriageService.cs - UPDATED

Add transaction handling:

```csharp
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Resilience;

namespace TrueCommerce.Api.Application.Services;

public sealed class EventsTriageService(
    IResolutionAgentProvider provider,
    TrueCommerceDbContext dbContext,
    RetryPolicy retryPolicy,
    PersistenceFailureHandler persistenceHandler,
    IAuditLogService auditLogService) : IEventsTriageService
{
    public async Task<EventsTriageResponse> TriageAsync(EventsTriageRequest request, CancellationToken cancellationToken = default)
    {
        // Load partner from database
        var partner = await dbContext.Partners
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw new InvalidOperationException($"Partner '{request.PartnerId}' was not found in the database.");

        // Log triage interaction
        var promptJson = System.Text.Json.JsonSerializer.Serialize(new { request.CorrelationId, request.SourceSystem, request.SourceFormat, EventCount = request.Events.Count });

        // Get triage response from provider (LLM or deterministic fallback)
        var response = await provider.TriageAsync(request, cancellationToken);

        // Log LLM response
        var responseJson = System.Text.Json.JsonSerializer.Serialize(new { response.Classification, response.Severity, response.Confidence, response.AiStatus });
        await auditLogService.LogLlmInteractionAsync(
            anomalyId: null,
            triagedEventId: null,
            partnerId: partner.Id,
            correlationId: request.CorrelationId,
            eventType: "TRIAGE_CLASSIFICATION",
            promptSent: promptJson,
            responsereceived: responseJson,
            reasoning: $"LLM classified as {response.Classification} with severity {response.Severity}/10, confidence {response.Confidence:P}",
            success: !response.FallbackReason?.Contains("failed", System.StringComparison.OrdinalIgnoreCase) ?? true,
            errorMessage: response.FallbackReason,
            cancellationToken: cancellationToken);

        // Parse classification to enum
        var classification = Enum.TryParse<ErrorCategory>(response.Classification, ignoreCase: true, out var category)
            ? category
            : ErrorCategory.Unknown;

        // Find corresponding canonical event
        var canonicalEvent = await dbContext.CanonicalEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.PartnerId == partner.Id && item.CorrelationId == request.CorrelationId, cancellationToken);

        // Create TriagedEvent record
        var triageId = Guid.NewGuid();
        var triagedEvent = new TriagedEvent
        {
            Id = triageId,
            CanonicalEventId = canonicalEvent?.Id ?? Guid.Empty,
            PartnerId = partner.Id,
            CorrelationId = request.CorrelationId,
            ErrorCategory = response.Classification,
            Severity = response.Severity,
            RemediationHint = response.Remediation,
            FallbackUsed = response.AiStatus == "Fallback",
            ModelName = response.ModelName,
            ModelVersion = response.ModelVersion,
            Confidence = response.Confidence,
            Summary = response.Classification,
            EvidenceJson = System.Text.Json.JsonSerializer.Serialize(request.Events),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        dbContext.TriagedEvents.Add(triagedEvent);

        // Log state change to Triaged
        await auditLogService.LogStateChangeAsync(
            anomalyId: null,
            triagedEventId: triageId,
            partnerId: partner.Id,
            correlationId: request.CorrelationId,
            eventType: "TRIAGE_STATE_CHANGE",
            initialState: "Pending",
            finalState: "Triaged",
            reasoning: $"Event triaged as {response.Classification}",
            success: true,
            cancellationToken: cancellationToken);

        // Create Anomaly record if severity indicates actionable issue (threshold: >= 3)
        var anomalyId = Guid.NewGuid();
        if (response.Severity >= 3)
        {
            var anomaly = new Anomaly
            {
                Id = anomalyId,
                PartnerId = partner.Id,
                Title = $"{response.Classification}: {request.CorrelationId}",
                Status = "Open",
                Severity = response.Severity,
                DetectedAtUtc = DateTimeOffset.UtcNow,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                Description = response.Remediation
            };
            dbContext.Anomalies.Add(anomaly);

            // Log anomaly creation
            await auditLogService.LogStateChangeAsync(
                anomalyId: anomalyId,
                triagedEventId: triageId,
                partnerId: partner.Id,
                correlationId: request.CorrelationId,
                eventType: "ANOMALY_CREATED",
                initialState: "None",
                finalState: $"Open (Severity {response.Severity}/10)",
                reasoning: $"Auto-created anomaly: severity {response.Severity} >= threshold of 3 (Medium or higher)",
                success: true,
                cancellationToken: cancellationToken);
        }

        // ============================================================================
        // TRANSACTION MANAGEMENT: Wrap triage and anomaly creation in a transaction
        // This ensures that if TriagedEvent creation fails, the Anomaly won't be created either.
        // ============================================================================
        await persistenceHandler.TryExecuteAsync(
            async () => await retryPolicy.ExecuteAsync(
                async () => await dbContext.ExecuteInTransactionAsync(
                    async () => await dbContext.SaveChangesAsync(cancellationToken),
                    System.Data.IsolationLevel.ReadCommitted,
                    cancellationToken),
                "SaveTriagedEventWithTransaction",
                cancellationToken),
            "SaveTriagedEventWithTransaction",
            "TriagedEvent");

        // Add triaged event ID and anomaly ID to response
        response.Id = triageId;
        // Store anomaly ID in response as extension property
        response.AnomalyId = response.Severity >= 3 ? anomalyId : null;

        return response;
    }
}
```

---

## Database Migration

Create a new migration to add the RowVersion column:

```bash
dotnet ef migrations add AddRowVersionConcurrencyTokens
```

This migration will generate SQL similar to:

### For SQL Server:
```sql
ALTER TABLE [Partners] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
ALTER TABLE [RawEvents] ADD [RowVersion] ROWVERSION NOT NULL DEFAULT @@version;
-- ... repeat for all tables
```

### For PostgreSQL:
```sql
ALTER TABLE "Partners" ADD COLUMN "RowVersion" xmin;
ALTER TABLE "RawEvents" ADD COLUMN "RowVersion" xmin;
-- ... repeat for all tables
```

---

## Key Features Implemented

### 1. **Optimistic Concurrency Control**
- Added `[Timestamp]` attribute to `RowVersion` property
- Automatically managed by Entity Framework Core
- Prevents lost updates when multiple requests modify the same entity

### 2. **Explicit Transaction Management**
- `ExecuteInTransactionAsync()` extension method wraps operations
- Automatic rollback on concurrency or other exceptions
- Supports configurable isolation levels (default: ReadCommitted)

### 3. **Proper SaveChangesAsync Usage**
- All SaveChangesAsync calls now properly await
- Concurrency exceptions are caught and re-thrown with context
- Transactions ensure all-or-nothing semantics

### 4. **Isolation Levels**
- `ReadCommitted` (default): Prevents dirty reads
- Can be upgraded to `RepeatableRead` or `Serializable` for stricter isolation
- Configured per transaction based on operation requirements

---

## Testing Example

```csharp
// Example: Concurrent update scenario
[Test]
public async Task ShouldDetectConcurrencyConflict()
{
    var anomalyId = Guid.NewGuid();
    var anomaly = new Anomaly { Id = anomalyId, /* ... */ };
    dbContext.Anomalies.Add(anomaly);
    await dbContext.SaveChangesAsync();

    // Load the same anomaly in two different contexts
    var context1 = new TrueCommerceDbContext(options);
    var context2 = new TrueCommerceDbContext(options);

    var anomaly1 = await context1.Anomalies.FirstAsync(a => a.Id == anomalyId);
    var anomaly2 = await context2.Anomalies.FirstAsync(a => a.Id == anomalyId);

    // Modify in first context and save
    anomaly1.Status = "Resolved";
    await context1.SaveChangesAsync();

    // Try to modify in second context - should fail with concurrency exception
    anomaly2.Status = "Escalated";
    
    var ex = Assert.ThrowsAsync<DbUpdateConcurrencyException>(
        async () => await context2.SaveChangesAsync());
}
```

---

## Summary

These fixes provide:

✅ **ACID guarantees** - Transactions ensure atomicity  
✅ **Concurrency safety** - Row versioning prevents lost updates  
✅ **Proper async/await** - All database operations properly awaited  
✅ **Error handling** - Graceful handling of concurrency conflicts  
✅ **Configurability** - Isolation levels can be adjusted per operation  
✅ **Backward compatibility** - Existing code can use transaction helpers

