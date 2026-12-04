using System.Collections.Concurrent;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;

namespace ApecShield.Api.Hubs;

/// <inheritdoc cref="IExamConnectionRegistry"/>
internal sealed class InMemoryExamConnectionRegistry : IExamConnectionRegistry
{
    private static readonly TimeSpan MaxClockDrift = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ForgetAfter = TimeSpan.FromHours(12);

    private readonly ConcurrentDictionary<Guid, ExamConnection> _connections = new();
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _heartbeats = new();

    public ExamConnection? Register(ExamConnection connection, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ExamConnection? previous = null;
        _connections.AddOrUpdate(connection.AttemptId, connection, (_, existing) =>
        {
            previous = existing;
            return connection;
        });
        _heartbeats[connection.AttemptId] = now;
        Prune(now);
        return previous;
    }

    public bool Unregister(Guid attemptId, string connectionId) =>
        _connections.TryGetValue(attemptId, out var current)
        && string.Equals(current.ConnectionId, connectionId, StringComparison.Ordinal)
        && _connections.TryRemove(new KeyValuePair<Guid, ExamConnection>(attemptId, current));

    public bool IsConnected(Guid attemptId) => _connections.ContainsKey(attemptId);

    public HeartbeatCheck Heartbeat(Guid attemptId, string connectionId, HeartbeatDto beat, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(beat);
        if (!_connections.TryGetValue(attemptId, out var connection)
            || !string.Equals(connection.ConnectionId, connectionId, StringComparison.Ordinal))
        {
            return HeartbeatCheck.Ignored; // a replaced (aborted) connection
        }

        _heartbeats[attemptId] = now;
        lock (connection.Sync)
        {
            var detected = new List<ViolationType>(2);
            if (!beat.Visible && !connection.HiddenKnown)
            {
                detected.Add(ViolationType.TabHidden);
            }

            connection.HiddenKnown = !beat.Visible;
            if (connection.RequireFullscreen)
            {
                if (!beat.Fullscreen && !connection.FullscreenExitKnown)
                {
                    detected.Add(ViolationType.FullscreenExit);
                }

                connection.FullscreenExitKnown = !beat.Fullscreen;
            }

            var drift = !connection.ClockDriftReported && beat.ClientTime is { } client && (client - now).Duration() > MaxClockDrift;
            connection.ClockDriftReported |= drift;
            var persist = now - connection.LastPersistedAt >= connection.PersistInterval;
            if (persist)
            {
                connection.LastPersistedAt = now;
            }

            return new HeartbeatCheck(Accepted: true, persist, detected, drift);
        }
    }

    public void Acknowledge(Guid attemptId, ViolationType type)
    {
        if (!_connections.TryGetValue(attemptId, out var connection))
        {
            return;
        }

        lock (connection.Sync)
        {
            connection.HiddenKnown |= type == ViolationType.TabHidden;
            connection.FullscreenExitKnown |= type == ViolationType.FullscreenExit;
        }
    }

    public DateTimeOffset? LastHeartbeat(Guid attemptId) =>
        _heartbeats.TryGetValue(attemptId, out var at) ? at : null;

    private void Prune(DateTimeOffset now)
    {
        if (_heartbeats.Count < 5_000)
        {
            return;
        }

        foreach (var (attemptId, at) in _heartbeats)
        {
            if (now - at > ForgetAfter && !_connections.ContainsKey(attemptId))
            {
                _heartbeats.TryRemove(attemptId, out _);
            }
        }
    }
}
