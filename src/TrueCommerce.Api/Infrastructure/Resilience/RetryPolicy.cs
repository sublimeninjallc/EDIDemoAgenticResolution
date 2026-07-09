using Microsoft.Extensions.Logging;

namespace TrueCommerce.Api.Infrastructure.Resilience;

/// <summary>
/// Implements exponential backoff retry policy for database operations.
/// </summary>
public sealed class RetryPolicy
{
    private readonly ILogger<RetryPolicy> _logger;
    private readonly List<int> _retryDelaysMs;
    private const int MaxRetries = 5;

    public RetryPolicy(ILogger<RetryPolicy> logger)
    {
        _logger = logger;
        // Exponential backoff: 100ms, 200ms, 400ms, 800ms, 1600ms (max 1.6 seconds)
        _retryDelaysMs = new List<int> { 100, 200, 400, 800, 1600 };
    }

    /// <summary>
    /// Executes an async operation with exponential backoff retry logic.
    /// </summary>
    public async Task<T> ExecuteAsync<T>(
        Func<Task<T>> operation,
        string operationName,
        CancellationToken cancellationToken = default)
    {
        var attempt = 0;
        Exception? lastException = null;

        while (attempt < MaxRetries)
        {
            try
            {
                _logger.LogDebug("Executing operation '{OperationName}' (attempt {Attempt}/{MaxRetries})", operationName, attempt + 1, MaxRetries);
                return await operation().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                lastException = ex;
                attempt++;

                if (attempt >= MaxRetries)
                {
                    _logger.LogError(ex, "Operation '{OperationName}' failed after {MaxRetries} attempts", operationName, MaxRetries);
                    throw;
                }

                var delayMs = _retryDelaysMs[attempt - 1];
                _logger.LogWarning(ex, "Operation '{OperationName}' failed on attempt {Attempt}. Retrying in {DelayMs}ms", operationName, attempt, delayMs);

                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException("Operation was cancelled during retry delay", ex);
                }

                try
                {
                    await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
                }
                catch (TaskCanceledException tce)
                {
                    throw new OperationCanceledException("Operation was cancelled during retry delay", tce);
                }
            }
        }

        // This should never be reached, but just in case
        throw new InvalidOperationException($"Retry policy exhausted for operation '{operationName}'", lastException);
    }

    /// <summary>
    /// Executes an async void operation with exponential backoff retry logic.
    /// </summary>
    public async Task ExecuteAsync(
        Func<Task> operation,
        string operationName,
        CancellationToken cancellationToken = default)
    {
        var attempt = 0;
        Exception? lastException = null;

        while (attempt < MaxRetries)
        {
            try
            {
                _logger.LogDebug("Executing operation '{OperationName}' (attempt {Attempt}/{MaxRetries})", operationName, attempt + 1, MaxRetries);
                await operation().ConfigureAwait(false);
                return;
            }
            catch (Exception ex)
            {
                lastException = ex;
                attempt++;

                if (attempt >= MaxRetries)
                {
                    _logger.LogError(ex, "Operation '{OperationName}' failed after {MaxRetries} attempts", operationName, MaxRetries);
                    throw;
                }

                var delayMs = _retryDelaysMs[attempt - 1];
                _logger.LogWarning(ex, "Operation '{OperationName}' failed on attempt {Attempt}. Retrying in {DelayMs}ms", operationName, attempt, delayMs);

                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException("Operation was cancelled during retry delay", ex);
                }

                try
                {
                    await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
                }
                catch (TaskCanceledException tce)
                {
                    throw new OperationCanceledException("Operation was cancelled during retry delay", tce);
                }
            }
        }

        // This should never be reached, but just in case
        throw new InvalidOperationException($"Retry policy exhausted for operation '{operationName}'", lastException);
    }
}
