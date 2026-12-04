using ApecShield.Application.Features.Monitoring;

namespace ApecShield.Api.Hubs;

/// <summary>Server → teacher monitor messages of <c>/hubs/monitor</c>.</summary>
public interface IMonitorClient
{
    Task AttemptChanged(LiveAttemptDto attempt);

    Task Progress(AttemptProgressMessage progress);

    Task Violation(LiveViolationMessage violation);

    Task AttemptEnded(AttemptEndedMessage ended);

    Task HeartbeatState(HeartbeatStateMessage state);

    /// <summary>A student joined or left the lobby of a classroom session (F07).</summary>
    Task LobbyChanged(LobbyChangedMessage message);

    /// <summary>An AI job of the connected teacher finished; load it with <c>GET /ai/jobs/{jobId}</c>.</summary>
    Task AiJobCompleted(AiJobCompletedMessage message);
}
