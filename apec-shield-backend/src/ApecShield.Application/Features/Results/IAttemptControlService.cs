using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Results;

/// <summary>Teacher's live controls over attempts of their own tests (audited, pushed to student and monitor).</summary>
public interface IAttemptControlService
{
    Task<Result<RestoreResultDto>> RestoreAsync(Guid attemptId, RestoreAttemptRequest request, CancellationToken cancellationToken);

    Task<Result<AttemptTimeDto>> ForceEndAsync(Guid attemptId, TeacherActionRequest request, CancellationToken cancellationToken);

    Task<Result<AttemptTimeDto>> AddTimeAsync(Guid attemptId, AddTimeRequest request, CancellationToken cancellationToken);

    Task<Result<AddTimeAllResultDto>> AddTimeAllAsync(Guid testId, AddTimeRequest request, CancellationToken cancellationToken);
}
