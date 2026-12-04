using ApecShield.Application.Common.Results;
using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// The exam engine. The server is the only authority for time, state and violations: every call
/// checks ownership (404 otherwise), the exam session token and the attempt status.
/// </summary>
public interface IExamService
{
    /// <summary>Starts a new attempt or resumes a restored one (spec §6.3.1).</summary>
    Task<Result<AttemptStarted>> StartAsync(Guid testId, StartAttemptRequest request, ExamCaller caller,
        CancellationToken cancellationToken);

    Task<Result<AttemptStateDto>> GetStateAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken);

    /// <summary>Serves one question and moves the timing visit to it.</summary>
    Task<Result<StudentQuestionDto>> GetQuestionAsync(Guid attemptId, int position, ExamCaller caller,
        CancellationToken cancellationToken);

    Task<Result<SaveAnswerResultDto>> SaveAnswerAsync(Guid attemptId, int position, SaveAnswerRequest request,
        ExamCaller caller, CancellationToken cancellationToken);

    Task<Result<SubmitResultDto>> SubmitAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken);

    /// <summary>A client-reported event (REST, hub or beacon).</summary>
    Task<Result<ViolationOutcomeDto>> ReportViolationAsync(Guid attemptId, ReportViolationRequest request, ExamCaller caller,
        CancellationToken cancellationToken);

    /// <summary>A server-detected event for an attempt the caller holds a valid session for (hub checks).</summary>
    Task<Result<ViolationOutcomeDto>> RecordServerViolationAsync(Guid attemptId, ViolationType type, object? details,
        ExamCaller caller, CancellationToken cancellationToken);

    /// <summary>Validates a hub connection: ownership, token and <c>InProgress</c>.</summary>
    Task<Result<ExamConnectionInfo>> VerifyConnectionAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken);

    /// <summary>Pre-exam check: which start conditions fail right now (F08). 404 when the test is not visible.</summary>
    Task<Result<EligibilityDto>> EligibilityAsync(Guid testId, ExamCaller caller, CancellationToken cancellationToken);

    /// <summary>Persists the last heartbeat time (cheap single-row update; no-op unless in progress).</summary>
    Task PersistHeartbeatAsync(Guid attemptId, DateTimeOffset at, CancellationToken cancellationToken);
}
