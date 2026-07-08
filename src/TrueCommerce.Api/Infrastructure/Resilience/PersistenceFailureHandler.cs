using Microsoft.Extensions.Logging;

namespace TrueCommerce.Api.Infrastructure.Resilience;

/// <summary>
/// Handles persistence failures gracefully, allowing API responses to succeed
/// even when database operations fail (best-effort persistence).
/// </summary>
public sealed class PersistenceFailureHandler
{
    private readonly ILogger<PersistenceFailureHandler> _logger;

    public PersistenceFailureHandler(ILogger<PersistenceFailureHandler> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Executes a persistence operation with graceful failure handling.
    /// Returns true if successful, false if failed (but logs the error).
    /// </summary>
    public async Task<bool> TryExecuteAsync(
        Func<Task> operation,
        string operationName,
        string entityType)
    {
        try
        {
            await operation().ConfigureAwait(false);
            _logger.LogInformation("Persistence operation '{OperationName}' succeeded for {EntityType}", operationName, entityType);
            return true;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Persistence operation '{OperationName}' was cancelled for {EntityType}", operationName, entityType);
            return false;
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "Persistence operation '{OperationName}' timed out for {EntityType}. The API request will succeed, but data may not be persisted.", operationName, entityType);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persistence operation '{OperationName}' failed for {EntityType}. The API request will succeed, but data may not be persisted. Error: {ErrorMessage}", operationName, entityType, ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Executes a persistence operation and returns a value, with graceful failure handling.
    /// </summary>
    public async Task<(bool Success, T? Value)> TryExecuteAsync<T>(
        Func<Task<T>> operation,
        string operationName,
        string entityType,
        T? fallbackValue = default)
    {
        try
        {
            var result = await operation().ConfigureAwait(false);
            _logger.LogInformation("Persistence operation '{OperationName}' succeeded for {EntityType}", operationName, entityType);
            return (true, result);
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Persistence operation '{OperationName}' was cancelled for {EntityType}", operationName, entityType);
            return (false, fallbackValue);
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "Persistence operation '{OperationName}' timed out for {EntityType}. Using fallback value.", operationName, entityType);
            return (false, fallbackValue);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Persistence operation '{OperationName}' failed for {EntityType}. Using fallback value. Error: {ErrorMessage}", operationName, entityType, ex.Message);
            return (false, fallbackValue);
        }
    }
}
