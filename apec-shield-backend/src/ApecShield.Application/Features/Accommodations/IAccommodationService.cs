using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Accommodations;

/// <summary>Standing accommodations (F09), managed by Admin. Unknown or non-student ids are 404.</summary>
public interface IAccommodationService
{
    Task<IReadOnlyList<AccommodationDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<AccommodationDto>> SaveAsync(Guid studentId, SaveAccommodationRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid studentId, CancellationToken cancellationToken);
}
