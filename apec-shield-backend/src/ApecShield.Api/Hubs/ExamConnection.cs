using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary>
/// The live hub connection of an attempt and the state needed to cross-check heartbeats. Mutable
/// members are guarded by <see cref="Sync"/>.
/// </summary>
internal sealed class ExamConnection(
    Guid attemptId,
    string connectionId,
    string tabId,
    HubCallerContext context,
    bool requireFullscreen,
    TimeSpan persistInterval,
    DateTimeOffset connectedAt)
{
    public Guid AttemptId { get; } = attemptId;

    public string ConnectionId { get; } = connectionId;

    /// <summary>Random id of the browser tab (same tab reconnecting is not a second session).</summary>
    public string TabId { get; } = tabId;

    public bool RequireFullscreen { get; } = requireFullscreen;

    public TimeSpan PersistInterval { get; } = persistInterval;

    public Lock Sync { get; } = new();

    public DateTimeOffset LastPersistedAt { get; set; } = connectedAt;

    /// <summary>The page is known to be hidden (reported or already detected) until a visible heartbeat.</summary>
    public bool HiddenKnown { get; set; }

    /// <summary>Full screen is known to be left (reported or already detected) until a full-screen heartbeat.</summary>
    public bool FullscreenExitKnown { get; set; }

    public bool ClockDriftReported { get; set; }

    public void Abort() => context.Abort();
}
