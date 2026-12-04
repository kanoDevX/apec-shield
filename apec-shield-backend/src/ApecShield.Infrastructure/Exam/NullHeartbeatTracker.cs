using ApecShield.Application.Features.Exam;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Default when no hub runs in this process: only the persisted heartbeat counts.</summary>
internal sealed class NullHeartbeatTracker : IHeartbeatTracker
{
    public DateTimeOffset? LastHeartbeat(Guid attemptId) => null;

    public bool IsConnected(Guid attemptId) => false;
}
