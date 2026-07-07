using System.Collections.Concurrent;
using System.Threading.Channels;

namespace TrueCommerce.Api.Application;

public sealed record SystemLogEntry(DateTimeOffset TimestampUtc, string Level, string Source, string Message);

public sealed class SystemLogStream
{
    private const int MaxEntries = 200;
    private readonly ConcurrentQueue<SystemLogEntry> _entries = new();
    private readonly Channel<SystemLogEntry> _channel = Channel.CreateUnbounded<SystemLogEntry>();

    public void Append(string level, string source, string message)
    {
        var entry = new SystemLogEntry(DateTimeOffset.UtcNow, level, source, message);
        _entries.Enqueue(entry);
        while (_entries.Count > MaxEntries && _entries.TryDequeue(out _)) { }
        _channel.Writer.TryWrite(entry);
    }

    public IReadOnlyList<SystemLogEntry> Snapshot()
    {
        return _entries.ToArray();
    }

    public IAsyncEnumerable<SystemLogEntry> StreamAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
