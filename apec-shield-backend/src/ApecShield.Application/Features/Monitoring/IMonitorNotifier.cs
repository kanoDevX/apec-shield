namespace ApecShield.Application.Features.Monitoring;

/// <summary>
/// Server → teacher monitor pushes, grouped by test (implemented by the SignalR monitor hub). Messages
/// carry ids, counts and statuses only; the snapshot endpoint supplies names for unknown rows.
/// </summary>
public interface IMonitorNotifier
{
    /// <summary>A new or resumed attempt, or a changed one (restore, added time).</summary>
    Task AttemptChangedAsync(Guid testId, LiveAttemptDto attempt, CancellationToken cancellationToken);

    /// <summary>Answer progress; implementations may drop messages to keep at most one per attempt every few seconds.</summary>
    Task ProgressAsync(Guid testId, AttemptProgressMessage progress, CancellationToken cancellationToken);

    Task ViolationAsync(Guid testId, LiveViolationMessage violation, CancellationToken cancellationToken);

    Task AttemptEndedAsync(Guid testId, AttemptEndedMessage ended, CancellationToken cancellationToken);

    Task HeartbeatStateAsync(Guid testId, HeartbeatStateMessage state, CancellationToken cancellationToken);

    /// <summary>A student joined or left (kicked) a classroom session's lobby (F07).</summary>
    Task LobbyChangedAsync(Guid testId, LobbyChangedMessage message, CancellationToken cancellationToken);

    /// <summary>Sent to the teacher's own connections (not a test group): an AI job of theirs finished.</summary>
    Task AiJobCompletedAsync(Guid teacherId, AiJobCompletedMessage message, CancellationToken cancellationToken);
}
