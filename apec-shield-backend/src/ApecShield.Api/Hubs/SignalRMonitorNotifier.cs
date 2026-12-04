using System.Collections.Concurrent;
using ApecShield.Application.Features.Monitoring;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary>
/// <see cref="IMonitorNotifier"/> over the monitor hub: messages go to the test's group. Progress is
/// throttled to one message per attempt every <see cref="ProgressInterval"/>; the monitor catches up
/// with the next one (or the snapshot), so a dropped progress message loses nothing important.
/// </summary>
internal sealed class SignalRMonitorNotifier(IHubContext<MonitorHub, IMonitorClient> hub, TimeProvider time) : IMonitorNotifier
{
    public static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(5);
    private const int PruneThreshold = 5_000;
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _lastProgress = new();

    public Task AttemptChangedAsync(Guid testId, LiveAttemptDto attempt, CancellationToken cancellationToken) =>
        Group(testId).AttemptChanged(attempt);

    public Task ProgressAsync(Guid testId, AttemptProgressMessage progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var now = time.GetUtcNow();
        if (_lastProgress.TryGetValue(progress.AttemptId, out var last) && now - last < ProgressInterval)
        {
            return Task.CompletedTask;
        }

        _lastProgress[progress.AttemptId] = now;
        Prune(now);
        return Group(testId).Progress(progress);
    }

    public Task ViolationAsync(Guid testId, LiveViolationMessage violation, CancellationToken cancellationToken) =>
        Group(testId).Violation(violation);

    public Task AttemptEndedAsync(Guid testId, AttemptEndedMessage ended, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ended);
        _lastProgress.TryRemove(ended.AttemptId, out _);
        return Group(testId).AttemptEnded(ended);
    }

    public Task HeartbeatStateAsync(Guid testId, HeartbeatStateMessage state, CancellationToken cancellationToken) =>
        Group(testId).HeartbeatState(state);

    public Task LobbyChangedAsync(Guid testId, LobbyChangedMessage message, CancellationToken cancellationToken) =>
        Group(testId).LobbyChanged(message);

    public Task AiJobCompletedAsync(Guid teacherId, AiJobCompletedMessage message, CancellationToken cancellationToken) =>
        hub.Clients.Group(MonitorHub.TeacherGroupFor(teacherId)).AiJobCompleted(message);

    private IMonitorClient Group(Guid testId) => hub.Clients.Group(MonitorHub.GroupFor(testId));

    private void Prune(DateTimeOffset now)
    {
        if (_lastProgress.Count < PruneThreshold)
        {
            return;
        }

        foreach (var (attemptId, at) in _lastProgress)
        {
            if (now - at > ProgressInterval)
            {
                _lastProgress.TryRemove(attemptId, out _);
            }
        }
    }
}
