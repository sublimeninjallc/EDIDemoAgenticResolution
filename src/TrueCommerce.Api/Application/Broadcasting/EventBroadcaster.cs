using TrueCommerce.Api.Application.Services;
using TrueCommerce.Api.Domain.Entities;
using TrueCommerce.Api.Infrastructure;

namespace TrueCommerce.Api.Application.Broadcasting;

public interface IEventBroadcaster
{
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    void SetEventIntervalMs(int intervalMs);
    int GetEventCount();
    bool IsRunning { get; }
}

public sealed class EventBroadcaster : IEventBroadcaster, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OperationalCatalog _catalog;
    private readonly SystemLogStream _logStream;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _broadcastTask;
    private int _eventIntervalMs = 2000;
    private int _eventCount;

    public bool IsRunning { get; private set; }

    private static readonly string[] EventTypes = new[]
    {
        "997Missing",
        "DelayedSync",
        "ConnectorTimeout",
        "AuthenticationFailure",
        "InvalidSchema",
        "DuplicatePayload",
        "MissingAcknowledgement",
        "DataQualityIssue",
    };

    private static readonly string[] SourceSystems = new[] { "EDI", "API", "ERP" };
    private static readonly string[] SourceFormats = new[] { "X12", "JSON", "XML" };

    public EventBroadcaster(IServiceScopeFactory scopeFactory, OperationalCatalog catalog, SystemLogStream logStream)
    {
        _scopeFactory = scopeFactory;
        _catalog = catalog;
        _logStream = logStream;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (IsRunning)
            return;

        IsRunning = true;
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _logStream.Append("Information", "EventBroadcaster", "Started");

        _broadcastTask = BroadcastEventsAsync(_cancellationTokenSource.Token);
        await Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!IsRunning)
            return;

        IsRunning = false;
        _cancellationTokenSource?.Cancel();

        if (_broadcastTask is not null)
        {
            try
            {
                await _broadcastTask;
            }
            catch (OperationCanceledException)
            {
                // Expected when stopping
            }
        }

        _logStream.Append("Information", "EventBroadcaster", "Stopped");
    }

    public void SetEventIntervalMs(int intervalMs)
    {
        _eventIntervalMs = Math.Max(100, intervalMs);
        _logStream.Append("Information", "EventBroadcaster", $"Interval set to {_eventIntervalMs}ms");
    }

    public int GetEventCount()
    {
        return _eventCount;
    }

    private async Task BroadcastEventsAsync(CancellationToken cancellationToken)
    {
        var random = new Random();

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var partner = _catalog.Partners[random.Next(_catalog.Partners.Count)];
                var eventType = EventTypes[random.Next(EventTypes.Length)];
                var sourceSystem = SourceSystems[random.Next(SourceSystems.Length)];
                var sourceFormat = SourceFormats[random.Next(SourceFormats.Length)];

                var request = new EventsTriageRequest
                {
                    PartnerId = partner.Id,
                    CorrelationId = $"SYN-{Guid.NewGuid():N}",
                    SourceSystem = sourceSystem,
                    SourceFormat = sourceFormat,
                    ObservedAtUtc = DateTimeOffset.UtcNow,
                    Events = new List<TriageEventItem>
                    {
                        new()
                        {
                            EventType = eventType,
                            ExternalReference = $"REF-{random.Next(100000):D5}",
                            RawPayload = $"Synthetic event: {eventType}"
                        }
                    }
                };

                using (var scope = _scopeFactory.CreateScope())
                {
                    var triageService = scope.ServiceProvider.GetRequiredService<IEventsTriageService>();
                    var response = await triageService.TriageAsync(request, cancellationToken);
                    _eventCount++;

                    _logStream.Append(
                        "Information",
                        "EventBroadcaster",
                        $"Synthetic event {_eventCount}: {eventType} from {partner.PartnerName} " +
                        $"[{response.Classification}] Severity: {response.Severity}");
                }

                await Task.Delay(_eventIntervalMs, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logStream.Append("Error", "EventBroadcaster", $"Error broadcasting event: {ex.Message}");
                await Task.Delay(1000, cancellationToken);
            }
        }
    }

    public void Dispose()
    {
        _cancellationTokenSource?.Dispose();
    }
}
