using TrueCommerce.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace TrueCommerce.Api.Infrastructure;

public static class SeedData
{
    public static void Initialize(TrueCommerceDbContext dbContext)
    {
        // Only seed Partners if they don't exist
        try
        {
            var existingPartners = dbContext.Partners.ToList();
            if (!existingPartners.Any())
            {
                var partners = new List<Partner>
                {
                    new()
                    {
                        Id = Guid.Parse("6b4e43a1-9f2a-48b7-8e2a-5d0b0d4c1e01"),
                        PartnerCode = "WMT",
                        PartnerName = "Walmart",
                        PartnerTier = "Tier1",
                        SourceSystem = "EDI",
                        IsActive = true,
                        CreatedAtUtc = DateTimeOffset.UtcNow,
                        UpdatedAtUtc = DateTimeOffset.UtcNow
                    },
                    new()
                    {
                        Id = Guid.Parse("28c14b9b-3c5e-4b6d-8d91-6a9a9f90b8ef"),
                        PartnerCode = "AMZ",
                        PartnerName = "Amazon",
                        PartnerTier = "Tier2",
                        SourceSystem = "API",
                        IsActive = true,
                        CreatedAtUtc = DateTimeOffset.UtcNow,
                        UpdatedAtUtc = DateTimeOffset.UtcNow
                    }
                };

                dbContext.Partners.AddRange(partners);
                dbContext.SaveChanges();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error seeding partners: {ex.Message}");
            throw;
        }

        // DO NOT auto-seed anomalies — let them be generated via /admin/reset-data endpoint
    }
}
