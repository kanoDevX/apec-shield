using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;

namespace ApecShield.Api.Hubs;

/// <summary>
/// Which hub connection belongs to which attempt, plus the last heartbeat per attempt. The in-memory
/// implementation serves one instance; a Redis-backed implementation can replace it for scale-out
/// (together with the SignalR Redis backplane) without changing the hub.
/// </summary>
internal interface IExamConnectionRegistry : IHeartbeatTracker
{
    /// <summary>Makes <paramref name="connection"/> the attempt's connection and returns the one it replaced.</summary>
    ExamConnection? Register(ExamConnection connection, DateTimeOffset now);

    /// <summary>Removes the connection if it is still the attempt's current one; returns whether it was.</summary>
    bool Unregister(Guid attemptId, string connectionId);

    HeartbeatCheck Heartbeat(Guid attemptId, string connectionId, HeartbeatDto beat, DateTimeOffset now);

    /// <summary>The client itself reported <paramref name="type"/>: later heartbeats showing it are not reported again.</summary>
    void Acknowledge(Guid attemptId, ViolationType type);
}
