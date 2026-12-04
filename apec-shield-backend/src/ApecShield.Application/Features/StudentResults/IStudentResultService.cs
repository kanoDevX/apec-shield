using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.StudentResults;

/// <summary><c>GET /me/attempts/{id}/result</c> — the caller's own attempts only (404 otherwise).</summary>
public interface IStudentResultService
{
    Task<Result<StudentResultDto>> GetAsync(Guid studentId, Guid attemptId, CancellationToken cancellationToken);
}
