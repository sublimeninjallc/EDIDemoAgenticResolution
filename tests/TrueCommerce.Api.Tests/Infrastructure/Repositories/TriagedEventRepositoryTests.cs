using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Repositories;
using Xunit;

namespace TrueCommerce.Api.Tests.Infrastructure.Repositories;

public class TriagedEventRepositoryTests : IDisposable
{
    private readonly TrueCommerceDbContext _dbContext;
    private readonly TriagedEventRepository _repository;

    public TriagedEventRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
            .UseInMemoryDatabase($"triagerepository-{Guid.NewGuid():N}")
            .Options;
        _dbContext = new TrueCommerceDbContext(options);
        _repository = new TriagedEventRepository(_dbContext);
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }

    private TriagedEvent CreateTriagedEvent(
        Guid? partnerId = null,
        string? correlationId = null,
        DateTimeOffset? createdAtUtc = null,
        int severity = 3)
    {
        return new TriagedEvent
        {
            Id = Guid.NewGuid(),
            CanonicalEventId = Guid.NewGuid(),
            PartnerId = partnerId ?? Guid.NewGuid(),
            CorrelationId = correlationId ?? $"TEST-{Guid.NewGuid()}",
            ErrorCategory = "TestError",
            Severity = severity,
            RemediationHint = "Test remediation",
            FallbackUsed = false,
            ModelName = "test-model",
            ModelVersion = "1.0",
            Confidence = 0.95m,
            Summary = "Test summary",
            EvidenceJson = "{}",
            CreatedAtUtc = createdAtUtc ?? DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    [Fact]
    public async Task AddAsync_WithValidEntity_SavesAndReturnsId()
    {
        // Arrange
        var triageEvent = CreateTriagedEvent();

        // Act
        await _repository.AddAsync(triageEvent);

        // Assert
        var retrieved = await _repository.GetByIdAsync(triageEvent.Id);
        retrieved.Should().NotBeNull();
        retrieved!.CorrelationId.Should().Be(triageEvent.CorrelationId);
    }

    [Fact]
    public async Task GetByIdAsync_WithValidId_ReturnEntity()
    {
        // Arrange
        var triageEvent = CreateTriagedEvent();
        await _repository.AddAsync(triageEvent);

        // Act
        var retrieved = await _repository.GetByIdAsync(triageEvent.Id);

        // Assert
        retrieved.Should().NotBeNull();
        retrieved!.Id.Should().Be(triageEvent.Id);
    }

    [Fact]
    public async Task GetByIdAsync_WithInvalidId_ReturnsNull()
    {
        // Act
        var retrieved = await _repository.GetByIdAsync(Guid.NewGuid());

        // Assert
        retrieved.Should().BeNull();
    }

    [Fact]
    public async Task GetByPartnerIdAsync_WithValidPartner_ReturnsFilteredResults()
    {
        // Arrange
        var partnerId = Guid.NewGuid();
        var event1 = CreateTriagedEvent(partnerId: partnerId);
        var event2 = CreateTriagedEvent(partnerId: partnerId);
        var event3 = CreateTriagedEvent(partnerId: Guid.NewGuid()); // Different partner

        await _repository.AddAsync(event1);
        await _repository.AddAsync(event2);
        await _repository.AddAsync(event3);

        // Act
        var results = await _repository.GetByPartnerIdAsync(partnerId);

        // Assert
        results.Should().HaveCount(2);
        results.Should().AllSatisfy(r => r.PartnerId.Should().Be(partnerId));
    }

    [Fact]
    public async Task GetByCorrelationIdAsync_WithValidCorrelationId_ReturnsEntity()
    {
        // Arrange
        var correlationId = "UNIQUE-CORR-123";
        var triageEvent = CreateTriagedEvent(correlationId: correlationId);
        await _repository.AddAsync(triageEvent);

        // Act
        var retrieved = await _repository.GetByCorrelationIdAsync(correlationId);

        // Assert
        retrieved.Should().NotBeNull();
        retrieved!.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsOrderedByCreatedAtUtcDescending()
    {
        // Arrange
        var baseTime = DateTimeOffset.UtcNow;
        var event1 = CreateTriagedEvent(createdAtUtc: baseTime.AddMinutes(-2));
        var event2 = CreateTriagedEvent(createdAtUtc: baseTime);
        var event3 = CreateTriagedEvent(createdAtUtc: baseTime.AddMinutes(-1));

        await _repository.AddAsync(event1);
        await Task.Delay(10);
        await _repository.AddAsync(event2);
        await Task.Delay(10);
        await _repository.AddAsync(event3);

        // Act
        var results = await _repository.GetRecentAsync(limit: 3);

        // Assert
        results.Should().HaveCount(3);
        results.First().CreatedAtUtc.Should().BeGreaterThanOrEqualTo(results.ElementAt(1).CreatedAtUtc);
        results.ElementAt(1).CreatedAtUtc.Should().BeGreaterThanOrEqualTo(results.Last().CreatedAtUtc);
    }

    [Fact]
    public async Task GetByErrorCategoryAsync_FiltersByCategory()
    {
        // Arrange - Using repository method that doesn't exist yet
        // This test documents the expected behavior
        var partnerId = Guid.NewGuid();

        // Create separate triaged events (can't modify after creation)
        _dbContext.TriagedEvents.Add(new TriagedEvent
        {
            Id = Guid.NewGuid(),
            CanonicalEventId = Guid.NewGuid(),
            PartnerId = partnerId,
            CorrelationId = "TEST-1",
            ErrorCategory = "MissingAcknowledgement",
            Severity = 4,
            RemediationHint = "Check acks",
            FallbackUsed = false,
            ModelName = "model",
            ModelVersion = "1.0",
            Confidence = 0.9m,
            Summary = "Missing ack",
            EvidenceJson = "{}",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });

        _dbContext.TriagedEvents.Add(new TriagedEvent
        {
            Id = Guid.NewGuid(),
            CanonicalEventId = Guid.NewGuid(),
            PartnerId = partnerId,
            CorrelationId = "TEST-2",
            ErrorCategory = "ConnectorTimeout",
            Severity = 3,
            RemediationHint = "Retry",
            FallbackUsed = false,
            ModelName = "model",
            ModelVersion = "1.0",
            Confidence = 0.85m,
            Summary = "Timeout",
            EvidenceJson = "{}",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });

        _dbContext.SaveChanges();

        // Act
        var results = await _repository.GetByErrorCategoryAsync("MissingAcknowledgement");

        // Assert
        results.Should().HaveCount(1);
        results.First().ErrorCategory.Should().Be("MissingAcknowledgement");
    }

    [Fact]
    public async Task GetByFilterAsync_FiltersBySeverity()
    {
        // Arrange
        _dbContext.TriagedEvents.Add(CreateTriagedEvent(severity: 2));
        _dbContext.TriagedEvents.Add(CreateTriagedEvent(severity: 3));
        _dbContext.TriagedEvents.Add(CreateTriagedEvent(severity: 4));
        _dbContext.TriagedEvents.Add(CreateTriagedEvent(severity: 5));
        _dbContext.SaveChanges();

        // Act
        var results = await _repository.GetByFilterAsync(minSeverity: 3, maxSeverity: 4);

        // Assert
        results.Should().HaveCount(2);
        results.Should().AllSatisfy(r => r.Severity.Should().BeGreaterThanOrEqualTo(3).And.BeLessThanOrEqualTo(4));
    }

    [Fact]
    public async Task UpdateAsync_WithValidEntity_UpdatesData()
    {
        // Arrange
        var triageEvent = CreateTriagedEvent();
        await _repository.AddAsync(triageEvent);

        var retrieved = await _repository.GetByIdAsync(triageEvent.Id);
        retrieved!.Summary = "Updated summary";

        // Act
        await _repository.UpdateAsync(retrieved);

        // Assert
        var updated = await _repository.GetByIdAsync(triageEvent.Id);
        updated!.Summary.Should().Be("Updated summary");
    }

    [Fact]
    public async Task RemoveAsync_WithValidId_DeletesEntity()
    {
        // Arrange
        var triageEvent = CreateTriagedEvent();
        await _repository.AddAsync(triageEvent);

        // Act
        await _repository.RemoveAsync(triageEvent.Id);

        // Assert
        var retrieved = await _repository.GetByIdAsync(triageEvent.Id);
        retrieved.Should().BeNull();
    }

    [Fact]
    public async Task CountAsync_ReturnsCorrectCount()
    {
        // Arrange
        await _repository.AddAsync(CreateTriagedEvent());
        await _repository.AddAsync(CreateTriagedEvent());
        await _repository.AddAsync(CreateTriagedEvent());

        // Act
        var count = await _repository.CountAsync();

        // Assert
        count.Should().Be(3);
    }

    [Fact]
    public async Task GetRecentAsync_WithLimitParameter_Respectslimit()
    {
        // Arrange
        await _repository.AddAsync(CreateTriagedEvent());
        await _repository.AddAsync(CreateTriagedEvent());
        await _repository.AddAsync(CreateTriagedEvent());
        await _repository.AddAsync(CreateTriagedEvent());
        await _repository.AddAsync(CreateTriagedEvent());

        // Act
        var results = await _repository.GetRecentAsync(limit: 3);

        // Assert
        results.Should().HaveCount(3);
    }
}
