using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace TrueCommerce.Api.Infrastructure;

/// <summary>
/// Extension methods for DbContext to manage transactions safely with proper isolation levels.
/// Provides automatic rollback on exception and proper resource cleanup.
/// </summary>
public static class DbContextTransactionExtensions
{
    /// <summary>
    /// Executes an operation within a database transaction with automatic rollback on exception.
    /// Uses ReadCommitted isolation level by default.
    /// </summary>
    /// <typeparam name="T">The return type of the operation</typeparam>
    /// <param name="dbContext">The database context</param>
    /// <param name="operation">The async operation to execute within the transaction</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The result of the operation</returns>
    /// <exception cref="InvalidOperationException">If a concurrency conflict is detected or operation fails</exception>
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
    /// <typeparam name="T">The return type of the operation</typeparam>
    /// <param name="dbContext">The database context</param>
    /// <param name="operation">The async operation to execute within the transaction</param>
    /// <param name="isolationLevel">The transaction isolation level to use</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The result of the operation</returns>
    /// <exception cref="InvalidOperationException">If a concurrency conflict is detected or operation fails</exception>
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
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry.",
                ex);
        }
        catch (Exception ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                $"An error occurred during transaction execution: {ex.Message}",
                ex);
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Executes an operation within a transaction without returning a value.
    /// Uses ReadCommitted isolation level by default.
    /// </summary>
    /// <param name="dbContext">The database context</param>
    /// <param name="operation">The async operation to execute within the transaction</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <exception cref="InvalidOperationException">If a concurrency conflict is detected or operation fails</exception>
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
    /// <param name="dbContext">The database context</param>
    /// <param name="operation">The async operation to execute within the transaction</param>
    /// <param name="isolationLevel">The transaction isolation level to use</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <exception cref="InvalidOperationException">If a concurrency conflict is detected or operation fails</exception>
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
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                "A concurrency conflict occurred. The entity was modified by another process. Please refresh and retry.",
                ex);
        }
        catch (Exception ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw new InvalidOperationException(
                $"An error occurred during transaction execution: {ex.Message}",
                ex);
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }
}
