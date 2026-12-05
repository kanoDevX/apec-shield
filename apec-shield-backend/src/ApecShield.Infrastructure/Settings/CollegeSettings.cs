using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Infrastructure.Settings;

/// <summary>College name and time zone: the Admin's setting when present, otherwise the host configuration.</summary>
internal static class CollegeSettings
{
    public static async Task<string> CollegeNameAsync(this ISystemSettings settings, CollegeOptions options,
        CancellationToken cancellationToken) =>
        await settings.GetAsync(SettingKeys.CollegeName, cancellationToken) is { Length: > 0 } name ? name : options.Name;

    public static async Task<string> TimeZoneIdAsync(this ISystemSettings settings, CollegeOptions options,
        CancellationToken cancellationToken) =>
        await settings.GetAsync(SettingKeys.CollegeTimeZone, cancellationToken) is { Length: > 0 } zone ? zone : options.TimeZone;

    public static async Task<TimeZoneInfo> TimeZoneAsync(this ISystemSettings settings, CollegeOptions options,
        CancellationToken cancellationToken) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(await settings.TimeZoneIdAsync(options, cancellationToken), out var zone)
            ? zone
            : TimeZoneInfo.Utc;
}
