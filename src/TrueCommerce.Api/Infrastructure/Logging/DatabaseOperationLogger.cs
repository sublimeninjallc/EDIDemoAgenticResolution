using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace TrueCommerce.Api.Infrastructure.Logging;

/// <summary>
/// Provides structured logging for database operations with timing and retry tracking.
/// </summary>
public sealed class DatabaseOperationLogger
{
    private readonly ILogger<DatabaseOperationLogger> _logger;

    public DatabaseOperationLogger(ILogger<DatabaseOperationLogger> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Logs a successful database operation with timing information.
    /// </summary>
    public void LogOperationSuccess(
        string operationName,
        string entityType,
        long elapsedMilliseconds,
        int? recordCount = null,
        int? retryCount = 0)
    {
        var message = recordCount.HasValue
            ? $"Database operation '{operationName}' completed for {entityType} ({recordCount} records) in {elapsedMilliseconds}ms"
            : $"Database operation '{operationName}' completed for {entityType} in {elapsedMilliseconds}ms";

        if (retryCount > 0)
        {
            message += $" (retried {retryCount} times)";
        }

        _logger.LogInformation("{Message}", message);
    }

    /// <summary>
    /// Logs a failed database operation with error details.
    /// </summary>
    public void LogOperationFailure(
        string operationName,
        string entityType,
        Exception ex,
        long elapsedMilliseconds,
        int? retryCount = 0,
        bool isFinal = true)
    {
        var retryInfo = retryCount > 0 ? $" (retry {retryCount})" : "";
        var finalInfo = isFinal ? " (final failure, no more retries)" : "";

        _logger.LogError(
            ex,
            "Database operation '{OperationName}' failed for {EntityType} after {ElapsedMs}ms{RetryInfo}{FinalInfo}. Error: {ErrorMessage}",
            operationName,
            entityType,
            elapsedMilliseconds,
            retryInfo,
            finalInfo,
            ex.Message);
    }

    /// <summary>
    /// Logs a database connection attempt.
    /// </summary>
    public void LogConnectionAttempt(int attemptNumber, int totalAttempts)
    {
        _logger.LogInformation("Database connection attempt {CurrentAttempt}/{TotalAttempts}", attemptNumber, totalAttempts);
    }

    /// <summary>
    /// Logs a database connection success.
    /// </summary>
    public void LogConnectionSuccess(long elapsedMilliseconds)
    {
        _logger.LogInformation("Database connection established successfully in {ElapsedMs}ms", elapsedMilliseconds);
    }

    /// <summary>
    /// Logs a database connection failure.
    /// </summary>
    public void LogConnectionFailure(Exception ex, int attemptNumber, int delayMs)
    {
        _logger.LogWarning(
            ex,
            "Database connection attempt {Attempt} failed. Retrying in {DelayMs}ms. Error: {ErrorMessage}",
            attemptNumber,
            delayMs,
            ex.Message);
    }

    /// <summary>
    /// Logs a migration attempt.
    /// </summary>
    public void LogMigrationStart()
    {
        _logger.LogInformation("Starting database migrations");
    }

    /// <summary>
    /// Logs successful migrations.
    /// </summary>
    public void LogMigrationSuccess(long elapsedMilliseconds)
    {
        _logger.LogInformation("Database migrations completed successfully in {ElapsedMs}ms", elapsedMilliseconds);
    }

    /// <summary>
    /// Logs migration failures.
    /// </summary>
    public void LogMigrationFailure(Exception ex)
    {
        _logger.LogWarning(ex, "Database migration failed. Database may be in an inconsistent state. Error: {ErrorMessage}", ex.Message);
    }

    /// <summary>
    /// Creates a scope for timing an operation.
    /// </summary>
    public IDisposable BeginOperation(string operationName, string entityType)
    {
        var stopwatch = Stopwatch.StartNew();
        return new DatabaseOperationScope(stopwatch, operationName, entityType, this);
    }

    private sealed class DatabaseOperationScope : IDisposable
    {
        private readonly Stopwatch _stopwatch;
        private readonly string _operationName;
        private readonly string _entityType;
        private readonly DatabaseOperationLogger _logger;
        private bool _disposed;

        public DatabaseOperationScope(
            Stopwatch stopwatch,
            string operationName,
            string entityType,
            DatabaseOperationLogger logger)
        {
            _stopwatch = stopwatch;
            _operationName = operationName;
            _entityType = entityType;
            _logger = logger;
        }

        public void Dispose()
        {
            if (_disposed) return;

            _stopwatch.Stop();
            _logger.LogOperationSuccess(_operationName, _entityType, _stopwatch.ElapsedMilliseconds);
            _disposed = true;
        }
    }
}
