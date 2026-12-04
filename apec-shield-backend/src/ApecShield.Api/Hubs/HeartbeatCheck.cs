using ApecShield.Domain.Attempts;

namespace ApecShield.Api.Hubs;

/// <summary>Result of registering a heartbeat.</summary>
/// <param name="Accepted">The heartbeat came from the attempt's current connection.</param>
/// <param name="PersistDue">The persisted <c>LastHeartbeatAt</c> should be refreshed now.</param>
/// <param name="Detected">Events the heartbeat shows that the client did not report (page hidden, full screen left).</param>
/// <param name="ClockDrift">The client clock is far from server time (reported once per connection).</param>
internal sealed record HeartbeatCheck(bool Accepted, bool PersistDue, IReadOnlyList<ViolationType> Detected, bool ClockDrift)
{
    public static HeartbeatCheck Ignored { get; } = new(Accepted: false, PersistDue: false, [], ClockDrift: false);
}
