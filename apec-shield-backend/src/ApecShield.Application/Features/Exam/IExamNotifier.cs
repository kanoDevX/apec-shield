using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Exam;

/// <summary>Server → exam client pushes (implemented by the SignalR exam hub).</summary>
public interface IExamNotifier
{
    Task AttemptTerminatedAsync(Guid attemptId, AttemptStatus status, string code, CancellationToken cancellationToken);

    Task WarningAsync(Guid attemptId, ViolationType type, int warningsLeft, CancellationToken cancellationToken);

    Task TimeAdjustedAsync(Guid attemptId, DateTimeOffset deadlineAt, CancellationToken cancellationToken);

    Task ForceSubmitAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>The per-question time of <paramref name="position"/> ran out: the client moves on (F06).</summary>
    Task QuestionExpiredAsync(Guid attemptId, int position, CancellationToken cancellationToken);

    /// <summary>The classroom session was paused or resumed (F07): hide or show the questions and resync the timer.</summary>
    Task SessionPausedAsync(Guid attemptId, bool paused, DateTimeOffset deadlineAt, int remainingSeconds,
        CancellationToken cancellationToken);
}
