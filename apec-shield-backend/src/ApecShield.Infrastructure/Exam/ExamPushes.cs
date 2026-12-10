using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Sessions;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Real-time pushes collected during a unit of work and sent only after it committed, so a client is
/// never told about a termination that was rolled back. A failed push never fails the request.
/// Monitor pushes go to the teacher's live view of the test.
/// </summary>
internal sealed partial class ExamPushes(IExamNotifier notifier, IMonitorNotifier monitor, ILobbyNotifier lobby,
    QuestionExpiryTimers expiry, ILogger<ExamPushes> logger)
{
    private readonly List<Func<CancellationToken, Task>> _pending = [];

    public void Terminated(Guid attemptId, AttemptStatus status, string code) =>
        _pending.Add(ct => notifier.AttemptTerminatedAsync(attemptId, status, code, ct));

    public void Warning(Guid attemptId, ViolationType type, int warningsLeft) =>
        _pending.Add(ct => notifier.WarningAsync(attemptId, type, warningsLeft, ct));

    public void TimeAdjusted(Guid attemptId, DateTimeOffset deadlineAt) =>
        _pending.Add(ct => notifier.TimeAdjustedAsync(attemptId, deadlineAt, ct));

    /// <summary>A timed question was served for the first time: push <c>QuestionExpired</c> at its deadline.</summary>
    public void QuestionClockStarted(Guid attemptId, int position, DateTimeOffset deadlineAt) =>
        _pending.Add(_ =>
        {
            expiry.Schedule(attemptId, position, deadlineAt);
            return Task.CompletedTask;
        });

    /// <summary>The attempt was paused or resumed with its classroom session.</summary>
    public void SessionPaused(Attempt attempt, DateTimeOffset now, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var paused = attempt.Status == AttemptStatus.Paused;
        var (id, deadline, remaining) = (attempt.Id, attempt.DeadlineAt, attempt.RemainingSeconds(now));
        _pending.Add(ct => notifier.SessionPausedAsync(id, paused, deadline, remaining, paused ? reason : null, ct));
    }

    public void LobbyChanged(Guid testId, LobbyChangedMessage message) =>
        _pending.Add(ct => monitor.LobbyChangedAsync(testId, message, ct));

    public void SessionChanged(ExamSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var (id, status, paused) = (session.Id, session.Status, session.IsPaused);
        _pending.Add(ct => lobby.SessionChangedAsync(id, status, paused, ct));
    }

    public void Kicked(Guid sessionId, Guid studentId) => _pending.Add(ct => lobby.KickedAsync(sessionId, studentId, ct));

    public void MonitorChanged(Guid testId, LiveAttemptDto row) =>
        _pending.Add(ct => monitor.AttemptChangedAsync(testId, row, ct));

    public void MonitorProgress(Attempt attempt, int? currentPosition)
    {
        var message = new AttemptProgressMessage(attempt.Id, attempt.Questions.Count(q => q.Answer is not null),
            attempt.Questions.Count, currentPosition);
        _pending.Add(ct => monitor.ProgressAsync(attempt.TestId, message, ct));
    }

    public void MonitorViolation(Attempt attempt, ViolationType type, ViolationAction action, DateTimeOffset at)
    {
        var message = new LiveViolationMessage(attempt.Id, type, action, at);
        _pending.Add(ct => monitor.ViolationAsync(attempt.TestId, message, ct));
    }

    public void MonitorEnded(Attempt attempt)
    {
        var message = new AttemptEndedMessage(attempt.Id, attempt.Status, attempt.EndedReason, attempt.Percent);
        _pending.Add(ct => monitor.AttemptEndedAsync(attempt.TestId, message, ct));
    }

    public void Reset() => _pending.Clear();

    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        var pending = _pending.ToList();
        _pending.Clear();
        foreach (var push in pending)
        {
            try
            {
                await push(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogPushFailed(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An exam push notification could not be delivered")]
    private static partial void LogPushFailed(ILogger logger, Exception exception);
}
