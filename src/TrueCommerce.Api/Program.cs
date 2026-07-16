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
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Server=localhost\\SQLEXPRESS01;Database=TrueCommerceDb;Trusted_Connection=True;TrustServerCertificate=True";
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

if (app.Environment.IsDevelopment())
{
    app.MapGet("/openapi/v1.json", () =>
    {
        var spec = """
        {
          "openapi": "3.0.0",
          "info": {
            "title": "TrueCommerce Agentic Resolution API",
            "version": "1.0.0",
            "description": "Event triage, agentic resolution, and operational orchestration platform"
          },
          "servers": [
            {
              "url": "http://localhost:5000",
              "description": "Development server"
            }
          ],
          "paths": {
            "/health": {
              "get": {
                "summary": "Health Check",
                "tags": ["System"],
                "responses": {
                  "200": {
                    "description": "API is healthy"
                  }
                }
              }
            },
            "/operational/partners": {
              "get": {
                "summary": "Get Partners",
                "tags": ["Operational"],
                "responses": {
                  "200": {
                    "description": "List of partners"
                  }
                }
              }
            },
            "/operational/anomalies": {
              "get": {
                "summary": "Get Anomalies",
                "tags": ["Operational"],
                "responses": {
                  "200": {
                    "description": "List of anomalies"
                  }
                }
              }
            },
            "/operational/events": {
              "get": {
                "summary": "Get Events",
                "tags": ["Operational"],
                "responses": {
                  "200": {
                    "description": "List of events"
                  }
                }
              }
            },
            "/events/triage": {
              "post": {
                "summary": "Triage Events",
                "tags": ["Triage"],
                "requestBody": {
                  "required": true,
                  "content": {
                    "application/json": {
                      "schema": {
                        "type": "object",
                        "properties": {
                          "partnerId": { "type": "string", "format": "uuid" },
                          "correlationId": { "type": "string" },
                          "sourceSystem": { "type": "string" },
                          "sourceFormat": { "type": "string" },
                          "observedAtUtc": { "type": "string", "format": "date-time" },
                          "events": { "type": "array" }
                        }
                      }
                    }
                  }
                },
                "responses": {
                  "200": {
                    "description": "Triage result with classification and severity"
                  }
                }
              }
            },
            "/anomalies/resolve": {
              "post": {
                "summary": "Resolve Anomaly",
                "tags": ["Resolution"],
                "requestBody": {
                  "required": true,
                  "content": {
                    "application/json": {
                      "schema": {
                        "type": "object",
                        "properties": {
                          "anomalyId": { "type": "string", "format": "uuid" },
                          "partnerId": { "type": "string", "format": "uuid" },
                          "triageResult": { "type": "object" },
                          "businessContext": { "type": "object" }
                        }
                      }
                    }
                  }
                },
                "responses": {
                  "200": {
                    "description": "Resolution trace with tools invoked and final status"
                  }
                }
              }
            },
            "/operational/triage-history": {
              "get": {
                "summary": "Get Triage History",
                "tags": ["History"],
                "responses": {
                  "200": {
                    "description": "List of triage results"
                  }
                }
              }
            },
            "/operational/resolution-history": {
              "get": {
                "summary": "Get Resolution History",
                "tags": ["History"],
                "responses": {
                  "200": {
                    "description": "List of resolution traces"
                  }
                }
              }
            },
            "/system/logs": {
              "get": {
                "summary": "Get System Logs",
                "tags": ["System"],
                "responses": {
                  "200": {
                    "description": "Array of log entries"
                  }
                }
              }
            },
            "/system/logs/stream": {
              "get": {
                "summary": "Stream System Logs (SSE)",
                "tags": ["System"],
                "responses": {
                  "200": {
                    "description": "Server-Sent Events stream of logs"
                  }
                }
              }
            }
          },
          "components": {
            "schemas": {}
          }
        }
        """;
        return Results.Content(spec, "application/json");
    }).ExcludeFromDescription();

}

if (app.Environment.IsDevelopment())
{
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
}

app.UseCors("Web");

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
