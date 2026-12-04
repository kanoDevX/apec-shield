namespace ApecShield.Application.Features.Exam;

/// <summary>Last heartbeat seen by this instance (fresher than the persisted value, which is written periodically).</summary>
public interface IHeartbeatTracker
{
    DateTimeOffset? LastHeartbeat(Guid attemptId);
}
