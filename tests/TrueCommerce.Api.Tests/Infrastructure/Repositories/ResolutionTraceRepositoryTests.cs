using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Repositories;
using Xunit;

namespace TrueCommerce.Api.Tests.Infrastructure.Repositories;

public class ResolutionTraceRepositoryTests : IDisposable
{
    private readonly TrueCommerceDbContext _dbContext;
    private readonly ResolutionTraceRepository _repository;

    public ResolutionTraceRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<TrueCommerceDbContext>()
            .UseInMemoryDatabase($"resolutionrepository-{Guid.NewGuid():N}")
            .Options;
        _dbContext = new TrueCommerceDbContext(options);
        _repository = new ResolutionTraceRepository(_dbContext);
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }

    private ResolutionTrace CreateResolutionTrace(
        Guid? anomalyId = null,
        Guid? partnerId = null,
        string resolutionState = "Resolved",
        decimal confidence = 0.95m)
    {
        return new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = anomalyId ?? Guid.NewGuid(),
            PartnerId = partnerId ?? Guid.NewGuid(),
            ResolutionState = resolutionState,
            RecommendedAction = "Test action",
            EscalationDecision = "No escalation",
            Confidence = confidence,
            TraceSummary = "Test summary",
            ModelName = "test-model",
            ModelVersion = "1.0",
            StartedAtUtc = DateTimeOffset.UtcNow,
            CompletedAtUtc = DateTimeOffset.UtcNow.AddSeconds(5),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    [Fact]
    public async Task AddAsync_WithValidEntity_SavesEntity()
    {
        // Arrange
        var trace = CreateResolutionTrace();

        // Act
        await _repository.AddAsync(trace);

        // Assert
        var retrieved = await _repository.GetByIdAsync(trace.Id);
        retrieved.Should().NotBeNull();
        retrieved!.Id.Should().Be(trace.Id);
    }

    [Fact]
    public async Task GetByIdAsync_WithValidId_ReturnsEntity()
    {
        // Arrange
        var trace = CreateResolutionTrace();
        await _repository.AddAsync(trace);

        // Act
        var retrieved = await _repository.GetByIdAsync(trace.Id);

        // Assert
        retrieved.Should().NotBeNull();
        retrieved!.Id.Should().Be(trace.Id);
    }

    [Fact]
    public async Task GetByAnomalyIdAsync_WithValidAnomalyId_ReturnsAllTracesForAnomaly()
    {
        // Arrange
        var anomalyId = Guid.NewGuid();
        var trace1 = CreateResolutionTrace(anomalyId: anomalyId);
        var trace2 = CreateResolutionTrace(anomalyId: anomalyId);
        var trace3 = CreateResolutionTrace(anomalyId: Guid.NewGuid()); // Different anomaly

        await _repository.AddAsync(trace1);
        await _repository.AddAsync(trace2);
        await _repository.AddAsync(trace3);

        // Act
        var results = await _repository.GetByAnomalyIdAsync(anomalyId);

        // Assert
        results.Should().HaveCount(2);
        results.Should().AllSatisfy(r => r.AnomalyId.Should().Be(anomalyId));
    }

    [Fact]
    public async Task GetByPartnerIdAsync_WithValidPartnerId_ReturnsFilteredResults()
    {
        // Arrange
        var partnerId = Guid.NewGuid();
        var trace1 = CreateResolutionTrace(partnerId: partnerId);
        var trace2 = CreateResolutionTrace(partnerId: partnerId);
        var trace3 = CreateResolutionTrace(partnerId: Guid.NewGuid()); // Different partner

        await _repository.AddAsync(trace1);
        await _repository.AddAsync(trace2);
        await _repository.AddAsync(trace3);

        // Act
        var results = await _repository.GetByPartnerIdAsync(partnerId);

        // Assert
        results.Should().HaveCount(2);
        results.Should().AllSatisfy(r => r.PartnerId.Should().Be(partnerId));
    }

    [Fact]
    public async Task GetByResolutionStateAsync_FiltersByState()
    {
        // Arrange
        await _repository.AddAsync(CreateResolutionTrace(resolutionState: "Resolved"));
        await _repository.AddAsync(CreateResolutionTrace(resolutionState: "Escalated"));
        await _repository.AddAsync(CreateResolutionTrace(resolutionState: "Resolved"));

        // Act
        var results = await _repository.GetByResolutionStateAsync("Resolved");

        // Assert
        results.Should().HaveCount(2);
        results.Should().AllSatisfy(r => r.ResolutionState.Should().Be("Resolved"));
    }

    [Fact]
    public async Task GetEscalatedAsync_ReturnsOnlyEscalatedTraces()
    {
        // Arrange
        var escalatedTrace = new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            ResolutionState = "Escalated",
            RecommendedAction = "Escalated action",
            EscalationDecision = "Human review required",
            Confidence = 0.8m,
            TraceSummary = "Needs escalation",
            ModelName = "model",
            ModelVersion = "1.0",
            StartedAtUtc = DateTimeOffset.UtcNow,
            CompletedAtUtc = DateTimeOffset.UtcNow.AddSeconds(5),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };

        await _repository.AddAsync(escalatedTrace);
        await _repository.AddAsync(CreateResolutionTrace()); // Non-escalated

        // Act
        var results = await _repository.GetEscalatedAsync();

        // Assert
        results.Should().HaveCount(1);
        results.First().EscalationDecision.Should().Be("Human review required");
    }

    [Fact]
    public async Task GetByConfidenceAsync_FiltersByMinConfidence()
    {
        // Arrange
        await _repository.AddAsync(CreateResolutionTrace(confidence: 0.7m));
        await _repository.AddAsync(CreateResolutionTrace(confidence: 0.85m));
        await _repository.AddAsync(CreateResolutionTrace(confidence: 0.95m));

        // Act
        var results = await _repository.GetByConfidenceAsync(minConfidence: 0.80m);

        // Assert
        results.Should().HaveCount(2);
        results.Should().AllSatisfy(r => r.Confidence.Should().BeGreaterThanOrEqualTo(0.80m));
    }

    [Fact]
    public async Task GetByDateRangeAsync_FiltersByDateRange()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        var pastTime = now.AddHours(-2);
        var futureTime = now.AddHours(2);

        var traceInRange = new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            ResolutionState = "Resolved",
            RecommendedAction = "Action",
            EscalationDecision = "No",
            Confidence = 0.9m,
            TraceSummary = "In range",
            ModelName = "model",
            ModelVersion = "1.0",
            StartedAtUtc = now,
            CompletedAtUtc = now.AddSeconds(5),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _dbContext.ResolutionTraces.Add(traceInRange);
        _dbContext.SaveChanges();

        // Act
        var results = await _repository.GetByDateRangeAsync(pastTime, futureTime);

        // Assert
        results.Should().HaveCount(1);
        results.First().CreatedAtUtc.Should().BeGreaterThanOrEqualTo(pastTime)
            .And.BeLessThanOrEqualTo(futureTime);
    }

    [Fact]
    public async Task GetRecentAsync_ReturnsOrderedByCreatedAtUtcDescending()
    {
        // Arrange
        var baseTime = DateTimeOffset.UtcNow;

        var trace1 = new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            ResolutionState = "Resolved",
            RecommendedAction = "Action",
            EscalationDecision = "No",
            Confidence = 0.9m,
            TraceSummary = "Summary",
            ModelName = "model",
            ModelVersion = "1.0",
            StartedAtUtc = baseTime,
            CompletedAtUtc = baseTime.AddSeconds(5),
            CreatedAtUtc = baseTime.AddMinutes(-2),
            UpdatedAtUtc = baseTime.AddMinutes(-2)
        };

        var trace2 = new ResolutionTrace
        {
            Id = Guid.NewGuid(),
            AnomalyId = Guid.NewGuid(),
            PartnerId = Guid.NewGuid(),
            ResolutionState = "Resolved",
            RecommendedAction = "Action",
            EscalationDecision = "No",
            Confidence = 0.9m,
            TraceSummary = "Summary",
            ModelName = "model",
            ModelVersion = "1.0",
            StartedAtUtc = baseTime,
            CompletedAtUtc = baseTime.AddSeconds(5),
            CreatedAtUtc = baseTime,
            UpdatedAtUtc = baseTime
        };

        await _repository.AddAsync(trace1);
        await Task.Delay(10);
        await _repository.AddAsync(trace2);

        // Act
        var results = await _repository.GetRecentAsync();

        // Assert
        results.First().CreatedAtUtc.Should().BeGreaterThanOrEqualTo(results.Last().CreatedAtUtc);
    }

    [Fact]
    public async Task UpdateAsync_WithValidEntity_UpdatesData()
    {
        // Arrange
        var trace = CreateResolutionTrace();
        await _repository.AddAsync(trace);

        var retrieved = await _repository.GetByIdAsync(trace.Id);
        retrieved!.TraceSummary = "Updated summary";

        // Act
        await _repository.UpdateAsync(retrieved);

        // Assert
        var updated = await _repository.GetByIdAsync(trace.Id);
        updated!.TraceSummary.Should().Be("Updated summary");
    }

    [Fact]
    public async Task RemoveAsync_WithValidId_DeletesEntity()
    {
        // Arrange
        var trace = CreateResolutionTrace();
        await _repository.AddAsync(trace);

        // Act
        await _repository.RemoveAsync(trace.Id);

        // Assert
        var retrieved = await _repository.GetByIdAsync(trace.Id);
        retrieved.Should().BeNull();
    }

    [Fact]
    public async Task CountAsync_ReturnsCorrectCount()
    {
        // Arrange
        await _repository.AddAsync(CreateResolutionTrace());
        await _repository.AddAsync(CreateResolutionTrace());
        await _repository.AddAsync(CreateResolutionTrace());

        // Act
        var count = await _repository.CountAsync();

        // Assert
        count.Should().Be(3);
    }
}
