using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Façade of the exam engine: every state-changing call runs in one transaction holding the attempt's
/// row lock (start: an application lock on test + student), saves once, and sends real-time pushes
/// only after the commit.
/// </summary>
internal sealed class ExamService(
    ApecShieldDbContext db,
    AttemptStarter starter,
    QuestionViewer viewer,
    AnswerRecorder recorder,
    ExamEvents events,
    ExamUnitOfWork unitOfWork,
    ExamPushes pushes,
    EligibilityChecker eligibility) : IExamService
{
    public Task<Result<EligibilityDto>> EligibilityAsync(Guid testId, ExamCaller caller, CancellationToken cancellationToken) =>
        eligibility.CheckAsync(testId, caller, cancellationToken);

    public Task<Result<AttemptStarted>> StartAsync(Guid testId, StartAttemptRequest request, ExamCaller caller,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(caller);
        return InTransactionAsync(ct => starter.StartAsync(testId, request, caller, ct), cancellationToken);
    }

    public Task<Result<AttemptStateDto>> GetStateAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken) =>
        viewer.GetStateAsync(attemptId, caller, cancellationToken);

    public Task<Result<StudentQuestionDto>> GetQuestionAsync(Guid attemptId, int position, ExamCaller caller,
        CancellationToken cancellationToken) =>
        LockedAsync(attemptId, ct => viewer.GetAsync(attemptId, position, caller, ct), cancellationToken);

    public async Task<Result<SaveAnswerResultDto>> SaveAnswerAsync(Guid attemptId, int position, SaveAnswerRequest request,
        ExamCaller caller, CancellationToken cancellationToken)
    {
        using var activity = Observability.ApecTelemetry.Source.StartActivity("exam.answer.save");
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var result = await SaveAnswerLockedAsync(attemptId, position, request, caller, cancellationToken);
        Observability.ApecTelemetry.AnswerSaveDuration.Record(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            new KeyValuePair<string, object?>("outcome", result.IsSuccess ? "saved" : "rejected"));
        return result;
    }

    private Task<Result<SaveAnswerResultDto>> SaveAnswerLockedAsync(Guid attemptId, int position, SaveAnswerRequest request,
        ExamCaller caller, CancellationToken cancellationToken) =>
        LockedAsync(attemptId, async ct =>
        {
            var saved = await recorder.SaveAsync(attemptId, position, request, caller, ct);
            if (saved.IsSuccess && saved.Value.Changed
                && db.Attempts.Local.FirstOrDefault(a => a.Id == attemptId) is { Status: AttemptStatus.InProgress } attempt)
            {
                pushes.MonitorProgress(attempt, position);
            }

            return saved;
        }, cancellationToken);

    public Task<Result<SubmitResultDto>> SubmitAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken) =>
        LockedAsync(attemptId, ct => events.SubmitAsync(attemptId, caller, ct), cancellationToken);

    public Task<Result<ViolationOutcomeDto>> ReportViolationAsync(Guid attemptId, ReportViolationRequest request,
        ExamCaller caller, CancellationToken cancellationToken) =>
        LockedAsync(attemptId, ct => events.ReportAsync(attemptId, request, caller, ct), cancellationToken);

    public Task<Result<ViolationOutcomeDto>> RecordServerViolationAsync(Guid attemptId, ViolationType type, object? details,
        ExamCaller caller, CancellationToken cancellationToken) =>
        LockedAsync(attemptId, ct => events.RecordServerAsync(attemptId, type, details, caller, ct), cancellationToken);

    public Task<Result<ExamConnectionInfo>> VerifyConnectionAsync(Guid attemptId, ExamCaller caller,
        CancellationToken cancellationToken) =>
        events.VerifyConnectionAsync(attemptId, caller, cancellationToken);

    public Task PersistHeartbeatAsync(Guid attemptId, DateTimeOffset at, CancellationToken cancellationToken) =>
        events.PersistHeartbeatAsync(attemptId, at, cancellationToken);

    private Task<T> LockedAsync<T>(Guid attemptId, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) =>
        unitOfWork.LockedAsync(attemptId, work, cancellationToken);

    private Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync(work, cancellationToken);
}
