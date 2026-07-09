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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Remove the existing DbContext and its options
            var dbContextDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(DbContextOptions<TrueCommerceDbContext>));
            if (dbContextDescriptor != null)
                services.Remove(dbContextDescriptor);

            // Remove DbContextOptions (without generic)
            var dbContextOptionsDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(DbContextOptions));
            if (dbContextOptionsDescriptor != null)
                services.Remove(dbContextOptionsDescriptor);

            // Add in-memory database for testing
            services.AddDbContext<TrueCommerceDbContext>(options =>
                options.UseInMemoryDatabase($"TrueCommerceTest-{Guid.NewGuid()}"),
                ServiceLifetime.Scoped);
        });

        builder.ConfigureAppConfiguration((context, config) =>
        {
            // Configure for testing
        });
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
