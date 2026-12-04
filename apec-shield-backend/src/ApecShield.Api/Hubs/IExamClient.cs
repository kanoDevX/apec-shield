namespace ApecShield.Api.Hubs;

/// <summary>Server → exam client messages of <c>/hubs/exam</c>.</summary>
public interface IExamClient
{
    Task AttemptTerminated(AttemptTerminatedMessage message);

    Task TimeAdjusted(TimeAdjustedMessage message);

    Task Warning(ExamWarningMessage message);

    Task ForceSubmit();

    Task QuestionExpired(QuestionExpiredMessage message);

    /// <summary>The classroom session was paused or resumed (F07).</summary>
    Task SessionPaused(SessionPausedMessage message);
}
