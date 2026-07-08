using Serilog.Core;
using Serilog.Events;
using TrueCommerce.Api.Application;

namespace TrueCommerce.Api.Infrastructure.Logging;

/// <summary>
/// Serilog sink that writes structured logs to SystemLogStream for UI streaming.
/// </summary>
public sealed class SystemLogStreamSink : ILogEventSink
{
    private readonly SystemLogStream _logStream;

    public SystemLogStreamSink(SystemLogStream logStream)
    {
        _logStream = logStream ?? throw new ArgumentNullException(nameof(logStream));
    }

    public void Emit(LogEvent logEvent)
    {
        var level = logEvent.Level.ToString();
        var source = logEvent.Properties.TryGetValue("SourceContext", out var sourceContext)
            ? sourceContext.ToString().Trim('"')
            : "Unknown";
        var message = logEvent.MessageTemplate.Render(logEvent.Properties);

        _logStream.Append(level, source, message);
    }
}
