using ApecShield.Application.Common.Results;
using ApecShield.Domain.Appeals;

namespace ApecShield.Application.Features.Appeals;

/// <summary>Appeals (F13).</summary>
public interface IAppealService
{
    Task<Result<StudentAppealDto>> CreateAsync(Guid studentId, Guid attemptId, CreateAppealRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<StudentAppealDto>>> MineAsync(Guid studentId, Guid attemptId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<AppealDto>>> ListAsync(Guid testId, AppealStatus? status, CancellationToken cancellationToken);

    Task<Result<AppealDto>> ResolveAsync(Guid appealId, ResolveAppealRequest request, CancellationToken cancellationToken);

    Task<Result<AcceptForAllResultDto>> AcceptForAllAsync(Guid testId, AcceptForAllRequest request, CancellationToken cancellationToken);
}
