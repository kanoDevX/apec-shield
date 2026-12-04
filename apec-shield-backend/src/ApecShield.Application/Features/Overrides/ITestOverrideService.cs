using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Overrides;

/// <summary>Per-student and per-group overrides of the caller's tests (F09). Foreign ids are 404.</summary>
public interface ITestOverrideService
{
    Task<Result<IReadOnlyList<TestOverrideDto>>> ListAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<TestOverrideDto>> CreateAsync(Guid testId, SaveTestOverrideRequest request, CancellationToken cancellationToken);

    Task<Result<TestOverrideDto>> UpdateAsync(Guid testId, Guid overrideId, SaveTestOverrideRequest request,
        CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid testId, Guid overrideId, CancellationToken cancellationToken);

    /// <summary>The effective terms of every student assigned to the test (overrides + accommodations).</summary>
    Task<Result<IReadOnlyList<StudentTermsDto>>> TermsAsync(Guid testId, CancellationToken cancellationToken);
}
