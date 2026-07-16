using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Formatting.Compact;
using Swashbuckle.AspNetCore.SwaggerGen;
using TrueCommerce.Api.Application;
using TrueCommerce.Api.Application.Agents;
using TrueCommerce.Api.Application.Broadcasting;
using TrueCommerce.Api.Application.Classification;
using TrueCommerce.Api.Application.Scoring;
using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Application.Tools;
using TrueCommerce.Api.Infrastructure;
using TrueCommerce.Api.Infrastructure.Logging;
using TrueCommerce.Api.Infrastructure.Repositories;
using TrueCommerce.Api.Infrastructure.Resilience;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog for structured logging with rolling daily files
var logDirectory = Path.Combine(AppContext.BaseDirectory, "logs");
Directory.CreateDirectory(logDirectory);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = null;
    options.JsonSerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TrueCommerce Agentic Resolution API",
        Version = "1.0.0",
        Description = "Event triage, agentic resolution, and operational orchestration platform for B2B integration anomalies",
        Contact = new OpenApiContact
        {
            Name = "TrueCommerce Development",
            Email = "gustavo.quintero.contact@gmail.com"
        }
    });

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = System.IO.Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (System.IO.File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});
builder.Services.AddCors(options =>
{
    options.AddPolicy("Web", policy =>
    {
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowAnyOrigin();
    });
});

builder.Services.AddDbContext<TrueCommerceDbContext>(options =>
{
    // Fail fast instead of silently falling back: a hardcoded fallback here once
    // pointed at a differently named database, splitting data by environment.
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException(
            "Connection string 'DefaultConnection' is not configured. Define it in appsettings.json " +
            "or via the ConnectionStrings__DefaultConnection environment variable.");
    options.UseSqlServer(connectionString);
    options.ConfigureWarnings(w =>
        w.Log(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

// Register resilience and logging infrastructure
builder.Services.AddSingleton<RetryPolicy>();
builder.Services.AddSingleton<PersistenceFailureHandler>();
builder.Services.AddSingleton<DatabaseOperationLogger>();

// Register repositories
builder.Services.AddScoped<TriagedEventRepository>();
builder.Services.AddScoped<ResolutionTraceRepository>();

// Register data reset service for testing
builder.Services.AddScoped<ResetDataService>();

// Register HTTP client for EventBroadcaster
builder.Services.AddHttpClient("TrueCommerceApi", client =>
{
    client.BaseAddress = new Uri("http://localhost:5000");
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.Configure<FoundryRuntimeOptions>(builder.Configuration.GetSection(FoundryRuntimeOptions.SectionName));

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton(OperationalCatalog.Create());
builder.Services.AddSingleton<SystemLogStream>();
builder.Services.AddSingleton<IErrorClassifier>(provider =>
{
    var options = provider.GetRequiredService<IOptions<FoundryRuntimeOptions>>();
    var deterministicClassifier = new ErrorClassifier();
    var logger = provider.GetRequiredService<ILogger<ErrorClassifierLLM>>();

    // Use LLM-based classifier if Azure OpenAI is configured, otherwise use rule-based
    if (!string.IsNullOrWhiteSpace(options.Value.Endpoint) && !string.IsNullOrWhiteSpace(options.Value.Deployment))
    {
        return new ErrorClassifierLLM(options, deterministicClassifier, logger);
    }

    return deterministicClassifier;
});
builder.Services.AddSingleton<ISeverityScorer, SeverityScorer>();
builder.Services.AddSingleton<DeterministicResolutionAgentProvider>();
builder.Services.AddSingleton<ToolCallOrchestrator>();
builder.Services.AddSingleton<IResolutionAgentProvider>(provider =>
{
    var options = provider.GetRequiredService<IOptions<FoundryRuntimeOptions>>();
    var classifier = provider.GetRequiredService<IErrorClassifier>();
    var scorer = provider.GetRequiredService<ISeverityScorer>();
    var deterministic = provider.GetRequiredService<DeterministicResolutionAgentProvider>();
    var toolOrchestrator = provider.GetRequiredService<ToolCallOrchestrator>();
    var logger = provider.GetRequiredService<ILogger<AzureFoundryAgentProvider>>();

    if (options.Value.FallbackMode == "Deterministic" || string.IsNullOrWhiteSpace(options.Value.Endpoint))
    {
        return deterministic;
    }

    return new AzureFoundryAgentProvider(options, classifier, scorer, deterministic, toolOrchestrator, logger);
});
builder.Services.AddSingleton<IOperationalTool>(sp =>
    new CheckPartnerHealthTool(sp.GetRequiredService<IHttpClientFactory>()));
builder.Services.AddSingleton<IOperationalTool>(sp =>
    new CheckSyncHistoryTool(sp.GetRequiredService<IHttpClientFactory>()));
builder.Services.AddSingleton<IOperationalTool>(sp =>
    new OpenInternalTicketTool(sp.GetRequiredService<IHttpClientFactory>()));
builder.Services.AddSingleton<IOperationalTool>(sp =>
    new NotifyPartnerOutreachTool(sp.GetRequiredService<IHttpClientFactory>()));
builder.Services.AddSingleton<IOperationalTool>(sp =>
    new EscalateToOperationsTool(sp.GetRequiredService<IHttpClientFactory>()));
builder.Services.AddSingleton<IOperationalToolRegistry, OperationalToolRegistry>();
builder.Services.AddScoped<IEventsTriageService>(provider =>
{
    return new EventsTriageService(
        provider.GetRequiredService<IResolutionAgentProvider>(),
        provider.GetRequiredService<TrueCommerceDbContext>(),
        provider.GetRequiredService<RetryPolicy>(),
        provider.GetRequiredService<PersistenceFailureHandler>(),
        provider.GetRequiredService<IAuditLogService>());
});
builder.Services.AddScoped<IAnomalyResolutionService>(provider =>
{
    return new AnomalyResolutionService(
        provider.GetRequiredService<IResolutionAgentProvider>(),
        provider.GetRequiredService<IOperationalToolRegistry>(),
        provider.GetRequiredService<TrueCommerceDbContext>(),
        provider.GetRequiredService<RetryPolicy>(),
        provider.GetRequiredService<PersistenceFailureHandler>(),
        provider.GetRequiredService<IAuditLogService>());
});
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddSingleton<IEventBroadcaster>(provider =>
{
    return new EventBroadcaster(
        provider.GetRequiredService<IServiceScopeFactory>(),
        provider.GetRequiredService<OperationalCatalog>(),
        provider.GetRequiredService<SystemLogStream>(),
        provider.GetRequiredService<IHttpClientFactory>());
});

// Configure Serilog for structured logging with rolling daily files and UI streaming
builder.Host.UseSerilog((context, serviceProvider, loggerConfig) =>
{
    var logStream = serviceProvider.GetRequiredService<SystemLogStream>();

    loggerConfig
        .MinimumLevel.Information()
        .WriteTo.Console()
        .WriteTo.File(
            path: Path.Combine(logDirectory, "truecommerce-.log"),
            rollingInterval: RollingInterval.Day,
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}",
            retainedFileCountLimit: 14)
        .WriteTo.Sink(new SystemLogStreamSink(logStream))
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithEnvironmentName();
});

var app = builder.Build();

// CORS must run before any middleware that serves cross-origin content —
// the UI's API Docs tab fetches the OpenAPI document from a sandboxed iframe,
// which fails without Access-Control-Allow-Origin on the response.
app.UseCors("Web");

// API documentation is a deliverable of this POC, so the generated OpenAPI
// document and Swagger UI are served in every environment (including the
// container, which runs as Production). /swagger/v1/swagger.json is the single
// source of truth; the UI's API Docs tab renders it with ReDoc.
app.UseSwagger(options =>
{
    options.RouteTemplate = "swagger/{documentName}/swagger.json";
});

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "TrueCommerce API v1.0");
    options.RoutePrefix = "swagger";
    options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.List);
    options.DefaultModelsExpandDepth(2);
});

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<TrueCommerceDbContext>();
    var logStream = scope.ServiceProvider.GetRequiredService<SystemLogStream>();

    try
    {
        // Only run migrations for relational databases, not for in-memory
        if (dbContext.Database.IsRelational())
        {
            dbContext.Database.Migrate();
            logStream.Append("Information", "Startup", "Database migration succeeded or no changes were required.");
        }

        // Seed test data (which also calls EnsureCreated for non-relational databases)
        SeedData.Initialize(dbContext);
        logStream.Append("Information", "Startup", "Test data seeded successfully.");
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Database migration could not be applied at startup.");
        logStream.Append("Warning", "Startup", "Database migration could not be applied at startup.");
    }
}

// System Endpoints
app.MapGet("/health", () => Results.Ok(new { Status = "Healthy", Service = "TrueCommerce.Api" }))
    .WithName("GetHealth")
    .WithSummary("Health Check")
    .WithDescription("Returns the health status of the API service");

app.MapGet("/system/logs", (SystemLogStream logStream) =>
    Results.Ok(logStream.Snapshot()))
    .WithName("GetSystemLogs")
    .WithSummary("Get System Logs")
    .WithDescription("Returns the current snapshot of system logs");

app.MapGet("/system/logs/stream", async (HttpContext context, SystemLogStream logStream) =>
{
    context.Response.Headers.Append("Content-Type", "text/event-stream");
    context.Response.Headers.Append("Cache-Control", "no-cache");
    context.Response.Headers.Append("X-Accel-Buffering", "no");

    await foreach (var entry in logStream.StreamAsync(context.RequestAborted))
    {
        await context.Response.WriteAsync($"data: {System.Text.Json.JsonSerializer.Serialize(entry)}\n\n");
        await context.Response.Body.FlushAsync(context.RequestAborted);
    }
})
.ExcludeFromDescription();

app.MapControllers();

app.Run();
