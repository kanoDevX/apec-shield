using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Settings;

/// <summary>Feature flags stored in the database, read through Microsoft.FeatureManagement (F17).</summary>
public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(string name, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> EnabledAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<FeatureFlagDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<FeatureFlagDto>> SetAsync(string name, UpdateFeatureFlagRequest request, CancellationToken cancellationToken);
}
