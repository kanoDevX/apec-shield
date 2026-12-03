using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Setup;

/// <summary>First-run creation of the single Admin account from a one-time bootstrap secret.</summary>
public interface ISetupService
{
    Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken);

    /// <summary>Returns <see cref="ErrorType.NotFound"/> once an Admin exists (the endpoint "disappears").</summary>
    Task<Result> CreateAdminAsync(SetupAdminRequest request, CancellationToken cancellationToken);
}
