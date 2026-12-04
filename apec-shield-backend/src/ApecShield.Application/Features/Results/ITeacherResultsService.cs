using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Results;

/// <summary>Results, review and grading of the caller's own tests. Foreign ids behave like missing ones (404).</summary>
public interface ITeacherResultsService
{
    Task<Result<TestResultsDto>> ListAsync(Guid testId, TestResultsQuery query, CancellationToken cancellationToken);

    Task<Result<AttemptDetailDto>> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Sets points for questions of a finished attempt and recomputes its score.</summary>
    Task<Result<AttemptDetailDto>> GradeAsync(Guid attemptId, GradeAttemptRequest request, CancellationToken cancellationToken);

    Task<Result<IntegrityReportDto>> SetVerdictAsync(Guid attemptId, IntegrityVerdictRequest request, CancellationToken cancellationToken);

    /// <summary>Re-applies automatic grading to every finished attempt (after a key was fixed); teacher points are kept.</summary>
    Task<Result<RegradeResultDto>> RegradeAsync(Guid testId, CancellationToken cancellationToken);
}
