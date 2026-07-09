using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Domain.Entities;

namespace TrueCommerce.Api.Infrastructure.Repositories;

/// <summary>
/// Repository for ResolutionTrace data access with specialized queries.
/// </summary>
public sealed class ResolutionTraceRepository : IRepository<ResolutionTrace>
{
    private readonly TrueCommerceDbContext _dbContext;

    public ResolutionTraceRepository(TrueCommerceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ResolutionTrace?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IEnumerable<ResolutionTrace>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AddAsync(ResolutionTrace entity, CancellationToken cancellationToken = default)
    {
        _dbContext.ResolutionTraces.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(ResolutionTrace entity, CancellationToken cancellationToken = default)
    {
        // Check if entity is already tracked, if so use the tracked instance
        var existingEntry = _dbContext.ChangeTracker.Entries<ResolutionTrace>()
            .FirstOrDefault(e => e.Entity.Id == entity.Id);

        if (existingEntry != null)
        {
            // Entity is tracked, update its properties
            _dbContext.Entry(existingEntry.Entity).CurrentValues.SetValues(entity);
        }
        else
        {
            // Entity is not tracked, attach and update it
            _dbContext.ResolutionTraces.Update(entity);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Check if entity is already tracked
        var existingEntry = _dbContext.ChangeTracker.Entries<ResolutionTrace>()
            .FirstOrDefault(e => e.Entity.Id == id);

        if (existingEntry != null)
        {
            // Entity is tracked, remove it directly
            _dbContext.ResolutionTraces.Remove(existingEntry.Entity);
        }
        else
        {
            // Entity is not tracked, use ExecuteDeleteAsync to delete without loading
            await _dbContext.ResolutionTraces
                .Where(r => r.Id == id)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets resolution traces for a specific anomaly.
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetByAnomalyIdAsync(
        Guid anomalyId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .Where(r => r.AnomalyId == anomalyId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets resolution traces for a specific partner, ordered by creation date (most recent first).
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetByPartnerIdAsync(
        Guid partnerId,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .Where(r => r.PartnerId == partnerId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets recent resolution traces across all partners.
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetRecentAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets resolution traces by resolution state (e.g., "Resolved", "Escalated").
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetByResolutionStateAsync(
        string resolutionState,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .Where(r => r.ResolutionState == resolutionState)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets escalated resolution traces.
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetEscalatedAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .Where(r => r.EscalationDecision == "Human review required")
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets resolution traces by confidence level filter.
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetByConfidenceAsync(
        decimal minConfidence,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .Where(r => r.Confidence >= minConfidence)
            .OrderByDescending(r => r.Confidence)
            .ThenByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets resolution traces by date range.
    /// </summary>
    public async Task<IEnumerable<ResolutionTrace>> GetByDateRangeAsync(
        DateTimeOffset startDate,
        DateTimeOffset endDate,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ResolutionTraces
            .AsNoTracking()
            .Where(r => r.CreatedAtUtc >= startDate && r.CreatedAtUtc <= endDate)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
