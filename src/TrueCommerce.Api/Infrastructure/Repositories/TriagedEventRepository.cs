using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Domain.Entities;

namespace TrueCommerce.Api.Infrastructure.Repositories;

/// <summary>
/// Repository for TriagedEvent data access with specialized queries.
/// </summary>
public sealed class TriagedEventRepository : IRepository<TriagedEvent>
{
    private readonly TrueCommerceDbContext _dbContext;

    public TriagedEventRepository(TrueCommerceDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TriagedEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IEnumerable<TriagedEvent>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AddAsync(TriagedEvent entity, CancellationToken cancellationToken = default)
    {
        _dbContext.TriagedEvents.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(TriagedEvent entity, CancellationToken cancellationToken = default)
    {
        // Check if entity is already tracked, if so use the tracked instance
        var existingEntry = _dbContext.ChangeTracker.Entries<TriagedEvent>()
            .FirstOrDefault(e => e.Entity.Id == entity.Id);

        if (existingEntry != null)
        {
            // Entity is tracked, update its properties
            _dbContext.Entry(existingEntry.Entity).CurrentValues.SetValues(entity);
        }
        else
        {
            // Entity is not tracked, attach and update it
            _dbContext.TriagedEvents.Update(entity);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Check if entity is already tracked
        var existingEntry = _dbContext.ChangeTracker.Entries<TriagedEvent>()
            .FirstOrDefault(e => e.Entity.Id == id);

        if (existingEntry != null)
        {
            // Entity is tracked, remove it directly
            _dbContext.TriagedEvents.Remove(existingEntry.Entity);
        }
        else
        {
            // Entity is not tracked, use ExecuteDeleteAsync to delete without loading
            await _dbContext.TriagedEvents
                .Where(e => e.Id == id)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets triage results for a specific partner, ordered by creation date (most recent first).
    /// </summary>
    public async Task<IEnumerable<TriagedEvent>> GetByPartnerIdAsync(
        Guid partnerId,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .AsNoTracking()
            .Where(e => e.PartnerId == partnerId)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets triage results by correlation ID.
    /// </summary>
    public async Task<TriagedEvent?> GetByCorrelationIdAsync(
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.CorrelationId == correlationId, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets recent triage results across all partners.
    /// </summary>
    public async Task<IEnumerable<TriagedEvent>> GetRecentAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets triage results by error category.
    /// </summary>
    public async Task<IEnumerable<TriagedEvent>> GetByErrorCategoryAsync(
        string errorCategory,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.TriagedEvents
            .AsNoTracking()
            .Where(e => e.ErrorCategory == errorCategory)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Gets triage results filtered by severity and date range.
    /// </summary>
    public async Task<IEnumerable<TriagedEvent>> GetByFilterAsync(
        int? minSeverity = null,
        int? maxSeverity = null,
        DateTimeOffset? createdAfter = null,
        DateTimeOffset? createdBefore = null,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.TriagedEvents.AsNoTracking();

        if (minSeverity.HasValue)
            query = query.Where(e => e.Severity >= minSeverity.Value);

        if (maxSeverity.HasValue)
            query = query.Where(e => e.Severity <= maxSeverity.Value);

        if (createdAfter.HasValue)
            query = query.Where(e => e.CreatedAtUtc >= createdAfter.Value);

        if (createdBefore.HasValue)
            query = query.Where(e => e.CreatedAtUtc <= createdBefore.Value);

        return await query
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
