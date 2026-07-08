using TrueCommerce.Api.Domain.Entities;

namespace TrueCommerce.Api.Infrastructure;

public static class SeedData
{
    public static void Initialize(TrueCommerceDbContext dbContext)
    {
        // Ensure database is created
        dbContext.Database.EnsureCreated();

        // Always clear anomalies and reseed interview scenarios
        var allAnomalies = dbContext.Anomalies.ToList();
        if (allAnomalies.Any())
        {
            dbContext.Anomalies.RemoveRange(allAnomalies);
            dbContext.SaveChanges();
        }

        var walmartId = Guid.Parse("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01");
        var amazonId = Guid.Parse("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef");

        // 4 Interview Scenarios for Clear Demo Narrative
        var anomalies = new List<Anomaly>
        {
            // Anomaly 1: Walmart Missing Daily Sync (HIGH SEVERITY, AUTO-ESCALATE)
            new()
            {
                Id = Guid.Parse("00010001-0000-0000-0000-000000000001"),
                PartnerId = walmartId,
                Title = "Walmart missing daily inventory sync for 12+ hours",
                Status = "Open",
                Severity = 9,
                DetectedAtUtc = DateTimeOffset.UtcNow.AddHours(-2),
                CreatedAtUtc = DateTimeOffset.UtcNow.AddHours(-2),
                UpdatedAtUtc = DateTimeOffset.UtcNow.AddHours(-2)
            },

            // Anomaly 2: Amazon Rate Limiting (MEDIUM SEVERITY, MANAGEABLE)
            new()
            {
                Id = Guid.Parse("00020002-0000-0000-0000-000000000002"),
                PartnerId = amazonId,
                Title = "Amazon API reporting rate limit on order events",
                Status = "Open",
                Severity = 5,
                DetectedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-30),
                CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-30),
                UpdatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-30)
            },

            // Anomaly 3: Walmart Resolved Example (SHOW COMPLETION)
            new()
            {
                Id = Guid.Parse("00030003-0000-0000-0000-000000000003"),
                PartnerId = walmartId,
                Title = "Walmart missing purchase order acknowledgement (EDI 997)",
                Status = "Resolved",
                Severity = 7,
                DetectedAtUtc = DateTimeOffset.UtcNow.AddHours(-3),
                CreatedAtUtc = DateTimeOffset.UtcNow.AddHours(-3),
                UpdatedAtUtc = DateTimeOffset.UtcNow.AddHours(-1)
            },

            // Anomaly 4: Amazon Authentication Failure (ESCALATED)
            new()
            {
                Id = Guid.Parse("00040004-0000-0000-0000-000000000004"),
                PartnerId = amazonId,
                Title = "Amazon authentication failure on API connector",
                Status = "Escalated",
                Severity = 8,
                DetectedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-15),
                CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-15),
                UpdatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-10)
            }
        };

        dbContext.Anomalies.AddRange(anomalies);
        dbContext.SaveChanges();
    }
}
