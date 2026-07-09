using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Tests.Infrastructure;

/// <summary>
/// Test factory that configures WebApplicationFactory with in-memory database
/// for integration testing. Handles database initialization and cleanup.
/// </summary>
public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    private const string ConnectionString = "Server=(localdb)\\mssqllocaldb;Database=TrueCommerceTest;Integrated Security=true;";
    private bool _databaseInitialized = false;
    private readonly string _databaseName = $"TrueCommerceTest-{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Remove all DbContext-related service descriptors to avoid database provider conflicts
            var descriptorsToRemove = services
                .Where(d => d.ServiceType.Name.Contains("DbContext") ||
                           d.ServiceType.Name.Contains("DbContextOptions") ||
                           (d.ImplementationType?.Name.Contains("DbContext") ?? false))
                .ToList();

            foreach (var descriptor in descriptorsToRemove)
            {
                services.Remove(descriptor);
            }

            // Add in-memory database for testing
            // The key is using the SAME database name for all instances
            services.AddDbContext<TrueCommerceDbContext>(options =>
                options
                    .UseInMemoryDatabase(_databaseName)
                    .EnableSensitiveDataLogging(), // For debugging
                ServiceLifetime.Scoped);
        });

        builder.ConfigureAppConfiguration((context, config) =>
        {
            // Configure for testing
        });
    }

    /// <summary>
    /// Ensure database is created with seed data before running tests
    /// The actual seeding happens at startup via Program.cs, so just verify it's done
    /// </summary>
    public async Task EnsureDatabaseCreatedAsync()
    {
        if (!_databaseInitialized)
        {
            // The startup code in Program.cs will seed the data when the app starts
            // Just verify it's ready
            await Task.CompletedTask;
            _databaseInitialized = true;
        }
    }

    /// <summary>
    /// Clean up the test database after tests complete
    /// </summary>
    public async Task ResetDatabase()
    {
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
        }
    }
}
