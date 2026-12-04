namespace ApecShield.Application.Features.Exam;

/// <summary>Last heartbeat seen by this instance (fresher than the persisted value, which is written periodically).</summary>
public interface IHeartbeatTracker
{
    DateTimeOffset? LastHeartbeat(Guid attemptId);

    /// <summary>Whether the attempt's exam client is connected to this instance right now.</summary>
    bool IsConnected(Guid attemptId);
}
