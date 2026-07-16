using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TrueCommerce.Api.Infrastructure;
using Xunit;

namespace TrueCommerce.Api.Tests.Infrastructure;

/// <summary>
/// Collection definition for integration tests that use WebApplicationFactory.
/// xUnit serializes all tests in the same collection, preventing parallel execution.
/// This is critical for tests sharing an in-memory database to avoid interference.
/// </summary>
[CollectionDefinition("API Integration Tests", DisableParallelization = true)]
public class ApiIntegrationTestCollection;

/// <summary>
/// Test factory that configures WebApplicationFactory with in-memory database
/// for integration testing. Provides per-test database isolation with unique
/// database names and scope management for DbContext instances.
///
/// Key features:
/// - Each test factory instance gets a unique in-memory database name (guid-based)
/// - DbContext is registered as Scoped for proper request/scope isolation
/// - Supports database reset and table clearing between tests
/// - Enables sensitive data logging for debugging
/// </summary>
public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    private const string ConnectionString = "Server=(localdb)\\mssqllocaldb;Database=TrueCommerceTest;Integrated Security=true;";
    private bool _databaseInitialized = false;

    /// <summary>
    /// Unique database name per test factory instance ensures test isolation.
    /// Each factory gets its own in-memory database scope.
    /// </summary>
    private readonly string _databaseName = $"TrueCommerceTest-{Guid.NewGuid():N}";

    public TestWebApplicationFactory()
    {
        // Reset database immediately after construction to ensure clean state
        _databaseInitialized = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // STEP 1: Remove existing DbContext service descriptors
            // This prevents duplicate registrations and database provider conflicts
            var descriptorsToRemove = services
                .Where(d => d.ServiceType.Name.Contains("DbContext") ||
                           d.ServiceType.Name.Contains("DbContextOptions") ||
                           (d.ImplementationType?.Name.Contains("DbContext") ?? false))
                .ToList();

            foreach (var descriptor in descriptorsToRemove)
            {
                services.Remove(descriptor);
            }

            // STEP 2: Register fresh DbContext for testing with per-factory isolation
            // ServiceLifetime.Scoped ensures a new DbContext instance per HTTP request/scope
            // UseInMemoryDatabase with unique name ensures test isolation
            services.AddDbContext<TrueCommerceDbContext>(options =>
                options
                    .UseInMemoryDatabase(_databaseName)
                    .EnableSensitiveDataLogging(), // Enable for debugging queries
                ServiceLifetime.Scoped);

            // STEP 3: Route the "TrueCommerceApi" named HttpClient (used by the
            // operational tools and the broadcaster for API self-calls) through the
            // in-process TestServer. Without this, tools try to reach a real
            // http://localhost:5000, which doesn't exist during tests — every tool
            // call fails and burns time on dead TCP connection attempts.
            services.AddHttpClient("TrueCommerceApi", client =>
            {
                client.BaseAddress = new Uri("http://localhost");
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
        });

        builder.ConfigureAppConfiguration((context, config) =>
        {
            // Tests must never call the real LLM endpoint (slow, rate-limited, and
            // non-deterministic). Force the deterministic provider regardless of the
            // developer's local Foundry configuration or user-secrets.
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Foundry:Endpoint"] = "",
                ["Foundry:ApiKey"] = "",
                ["Foundry:FallbackMode"] = "Deterministic"
            });
        });
    }

    /// <summary>
    /// Ensures the in-memory database is initialized with seeded data before tests run.
    /// Should be called in IAsyncLifetime.InitializeAsync() before any test logic.
    /// </summary>
    public async Task EnsureDatabaseCreatedAsync()
    {
        if (!_databaseInitialized)
        {
            using (var scope = Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
                await db.Database.EnsureCreatedAsync();
            }
            _databaseInitialized = true;
        }
    }

    /// <summary>
    /// CRITICAL: Clears all tables while preserving seeded data.
    /// Call this between tests to ensure clean state for each test.
    ///
    /// Deletion order respects foreign key relationships:
    /// 1. AuditLogs (references TriagedEvents, Anomalies, Partners)
    /// 2. ToolCallRecords (references ResolutionTraces)
    /// 3. ResolutionTraces (references Anomalies)
    /// 4. Anomalies (references TriagedEvents, Partners)
    /// 5. TriagedEvents (references CanonicalEvents, Partners)
    /// 6. CanonicalEvents (references RawEvents, Partners)
    /// 7. RawEvents (references Partners)
    /// Partners are last because they're referenced by many tables
    /// </summary>
    public async Task ClearAllTablesAsync()
    {
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();

            try
            {
                // Disable change tracking to improve performance during bulk delete
                db.ChangeTracker.AutoDetectChangesEnabled = false;

                // Clear in dependency order (leaf tables first, then parents)
                await db.AuditLogs.ExecuteDeleteAsync();
                await db.ToolCallRecords.ExecuteDeleteAsync();
                await db.ResolutionTraces.ExecuteDeleteAsync();
                await db.Anomalies.ExecuteDeleteAsync();
                await db.TriagedEvents.ExecuteDeleteAsync();
                await db.CanonicalEvents.ExecuteDeleteAsync();
                await db.RawEvents.ExecuteDeleteAsync();
                // Note: Partners are typically seeded and shouldn't be cleared
                // If tests require clearing partners too, uncomment below:
                // await db.Partners.ExecuteDeleteAsync();

                // Re-enable change tracking
                db.ChangeTracker.AutoDetectChangesEnabled = true;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "Failed to clear test database tables. Ensure all DbSets are properly defined in TrueCommerceDbContext. " +
                    "Check that foreign key constraints match the deletion order.", ex);
            }
        }
    }

    /// <summary>
    /// Completely resets the database: deletes and recreates it.
    /// Use when you need a fresh database state with seeded data.
    /// WARNING: This is slower than ClearAllTablesAsync() but guarantees a fresh state.
    /// </summary>
    public async Task ResetDatabaseAsync()
    {
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
            _databaseInitialized = true;
        }
    }

    /// <summary>
    /// Gets a fresh scoped DbContext instance for direct data access in tests.
    /// Use this when you need to query or manipulate data directly.
    /// IMPORTANT: Always dispose the returned scope when done.
    /// </summary>
    public IServiceScope CreateDatabaseScope()
    {
        return Services.CreateScope();
    }
}
