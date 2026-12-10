using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Sessions;

/// <summary>The teacher's side of classroom sessions. Foreign tests and sessions are 404.</summary>
public interface IExamSessionService
{
    Task<Result<ExamSessionDto>> CreateAsync(Guid testId, CreateExamSessionRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<ExamSessionDto>>> ListAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<ExamSessionDto>> GetAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken);

    Task<Result<SessionPinDto>> PinAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken);

    /// <summary>"Start for everyone": one attempt per lobby participant, all with the same start time.</summary>
    Task<Result<SessionStartResultDto>> StartAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Pauses every running attempt. <paramref name="reason"/> (≤ 200 characters) is shown to the students.</summary>
    Task<Result<ExamSessionDto>> PauseAsync(Guid testId, Guid sessionId, string? reason, CancellationToken cancellationToken);

    Task<Result<ExamSessionDto>> ResumeAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken);

    Task<Result<ExamSessionDto>> CloseAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken);

    Task<Result<ExamSessionDto>> KickAsync(Guid testId, Guid sessionId, Guid studentId, CancellationToken cancellationToken);
}
