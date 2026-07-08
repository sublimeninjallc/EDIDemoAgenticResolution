using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using TrueCommerce.Api.Infrastructure.Resilience;
using Xunit;

namespace TrueCommerce.Api.Tests.Infrastructure.Resilience;

public class RetryPolicyTests
{
    private readonly Mock<ILogger<RetryPolicy>> _mockLogger;
    private readonly RetryPolicy _retryPolicy;

    public RetryPolicyTests()
    {
        _mockLogger = new Mock<ILogger<RetryPolicy>>();
        _retryPolicy = new RetryPolicy(_mockLogger.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WithSuccessfulOperation_ReturnsResultOnFirstAttempt()
    {
        // Arrange
        var expectedResult = 42;
        var operation = new Func<Task<int>>(async () =>
        {
            await Task.Delay(10);
            return expectedResult;
        });

        // Act
        var result = await _retryPolicy.ExecuteAsync(operation, "TestOperation");

        // Assert
        result.Should().Be(expectedResult);
    }

    [Fact]
    public async Task ExecuteAsync_WithFailingOperationThenSuccess_RetriesAndReturnsResult()
    {
        // Arrange
        var attempts = 0;
        var operation = new Func<Task<int>>(async () =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw new TimeoutException("Operation timed out");
            }

            await Task.Delay(10);
            return 100;
        });

        // Act
        var result = await _retryPolicy.ExecuteAsync(operation, "TestOperation");

        // Assert
        result.Should().Be(100);
        attempts.Should().Be(3);
    }

    [Fact]
    public async Task ExecuteAsync_WithMaxRetriesExceeded_ThrowsException()
    {
        // Arrange
        var attempts = 0;
        var operation = new Func<Task<int>>(async () =>
        {
            attempts++;
            await Task.Delay(5);
            throw new InvalidOperationException("Always fails");
        });

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _retryPolicy.ExecuteAsync(operation, "TestOperation"));

        attempts.Should().Be(5); // Max retries
    }

    [Fact]
    public async Task ExecuteAsync_WithCancellation_CancelsDuringRetryDelay()
    {
        // Arrange
        var cts = new CancellationTokenSource();
        var attempts = 0;

        var operation = new Func<Task<int>>(async () =>
        {
            attempts++;
            if (attempts == 1)
            {
                cts.CancelAfter(50); // Cancel during first retry delay
                throw new TimeoutException("First attempt fails");
            }

            return 42;
        });

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _retryPolicy.ExecuteAsync(operation, "TestOperation", cts.Token));

        attempts.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_VoidOperation_WithSuccess_Completes()
    {
        // Arrange
        var executed = false;

        var operation = new Func<Task>(async () =>
        {
            await Task.Delay(10);
            executed = true;
        });

        // Act
        await _retryPolicy.ExecuteAsync(operation, "TestVoidOperation");

        // Assert
        executed.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_VoidOperation_WithFailingThenSuccess_Retries()
    {
        // Arrange
        var attempts = 0;

        var operation = new Func<Task>(async () =>
        {
            attempts++;
            if (attempts < 2)
            {
                throw new InvalidOperationException("Fails on first attempt");
            }

            await Task.Delay(10);
        });

        // Act
        await _retryPolicy.ExecuteAsync(operation, "TestVoidOperation");

        // Assert
        attempts.Should().Be(2);
    }

    [Fact]
    public async Task ExecuteAsync_ExponentialBackoff_IncreasesBetweenAttempts()
    {
        // Arrange
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var attempts = 0;
        var operation = new Func<Task<int>>(async () =>
        {
            attempts++;
            if (attempts < 3)
            {
                throw new TimeoutException("Fails");
            }

            return 42;
        });

        // Act
        var result = await _retryPolicy.ExecuteAsync(operation, "TestOperation");

        stopwatch.Stop();

        // Assert - Should take at least 300ms (100ms + 200ms delays)
        result.Should().Be(42);
        stopwatch.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(250);
    }
}
