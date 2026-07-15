using Xunit;
using Microsoft.Extensions.DependencyInjection;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Tests.Infrastructure;

/// <summary>
/// Base class for integration tests providing automatic DbContext isolation
/// and table cleanup between tests.
///
/// Usage:
///   public class MyIntegrationTests : IntegrationTestBase
///   {
///       [Fact]
///       public async Task MyTest()
///       {
///           var response = await Client.GetAsync("/api/endpoint");
///           // Test assertions
///       }
///   }
///
/// Features:
/// - Automatic factory creation and disposal
/// - Per-test database isolation (unique database per factory)
/// - Automatic table clearing between each test (via IAsyncLifetime)
/// - Easy access to HttpClient and DbContext for testing
/// - Proper scope management for dependency injection
/// </summary>
public abstract class IntegrationTestBase : IAsyncLifetime
{
    /// <summary>
    /// The test factory providing the WebApplication with in-memory database.
    /// Each test class gets one factory instance (shared across all test methods in the class).
    /// The factory's unique database name ensures isolation from other test classes.
    /// </summary>
    protected TestWebApplicationFactory? Factory { get; private set; }

    /// <summary>
    /// HttpClient for making requests to the test application.
    /// Automatically created from Factory.CreateClient().
    /// </summary>
    protected HttpClient? Client { get; private set; }

    /// <summary>
    /// Gets a fresh DbContext instance from the service provider.
    /// Use this to query/manipulate data directly in tests.
    /// IMPORTANT: Wrap in using() or call Dispose() on the returned scope.
    ///
    /// Example:
    ///   using var scope = GetDatabaseScope();
    ///   var db = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    ///   var partners = await db.Partners.ToListAsync();
    /// </summary>
    protected IServiceScope GetDatabaseScope()
    {
        return Factory!.CreateDatabaseScope();
    }

    /// <summary>
    /// IAsyncLifetime.InitializeAsync() - called before each test
    /// Creates a fresh factory and database, initializes the HttpClient.
    /// </summary>
    public async Task InitializeAsync()
    {
        // Create a new factory instance for this test
        // This ensures a unique in-memory database per test
        Factory = new TestWebApplicationFactory();

        // Create HttpClient from the factory
        Client = Factory.CreateClient();

        // Ensure the in-memory database is created with seeded data
        await Factory.EnsureDatabaseCreatedAsync();
    }

    /// <summary>
    /// IAsyncLifetime.DisposeAsync() - called after each test
    /// Clears test data and disposes resources.
    ///
    /// Cleanup order:
    /// 1. Clear all non-seeded tables (keeps seeded Partner data)
    /// 2. Dispose HttpClient
    /// 3. Dispose Factory (which disposes the WebApplication and in-memory database)
    /// </summary>
    public async Task DisposeAsync()
    {
        if (Factory != null)
        {
            try
            {
                // Clear all tables to ensure clean state for next test
                // This preserves seeded Partner data while removing test-created entities
                await Factory.ClearAllTablesAsync();
            }
            catch (Exception ex)
            {
                // Log but don't fail if cleanup fails - we still need to dispose
                System.Diagnostics.Debug.WriteLine($"Error clearing tables: {ex.Message}");
            }
        }

        // Dispose HttpClient
        Client?.Dispose();

        // Dispose Factory and the WebApplication
        Factory?.Dispose();
    }
}
