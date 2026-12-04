using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Sessions;

/// <summary>The student's side of classroom sessions (F07).</summary>
public interface IStudentSessionService
{
    /// <summary>Joins the open session whose current PIN matches (rate-limited per student).</summary>
    Task<Result<StudentSessionDto>> JoinAsync(Guid studentId, JoinSessionRequest request, CancellationToken cancellationToken);

    Task<Result<StudentSessionDto>> GetAsync(Guid studentId, Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Whether the student is an active (not kicked) participant of the session (lobby hub check).</summary>
    Task<bool> IsParticipantAsync(Guid studentId, Guid sessionId, CancellationToken cancellationToken);
}
