using System.Collections.Concurrent;
using System.Globalization;
using Serilog.Core;
using Serilog.Events;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>In-memory Serilog sink of the test host (registered as a service; picked up by <c>ReadFrom.Services</c>).</summary>
public sealed class CapturedLogs : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public int Count => _events.Count;

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    /// <summary>Everything a log store would keep: rendered messages, every property value and exceptions.</summary>
    public string Text() => string.Join('\n', _events.Select(e =>
        string.Join(' ', e.RenderMessage(CultureInfo.InvariantCulture),
            string.Join(' ', e.Properties.Select(p => $"{p.Key}={p.Value}")),
            e.Exception?.ToString() ?? string.Empty)));
}
