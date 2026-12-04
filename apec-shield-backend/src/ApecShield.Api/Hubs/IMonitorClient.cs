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
}
