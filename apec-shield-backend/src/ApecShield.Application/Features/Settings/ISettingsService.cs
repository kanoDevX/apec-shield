using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Settings;

/// <summary>Admin management of system settings (<c>/admin/settings</c>), audited with the old and new values.</summary>
public interface ISettingsService
{
    Task<IReadOnlyList<SettingDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<SettingDto>> SetAsync(string key, UpdateSettingRequest request, CancellationToken cancellationToken);

    Task<PublicInfoDto> PublicInfoAsync(CancellationToken cancellationToken);
}
