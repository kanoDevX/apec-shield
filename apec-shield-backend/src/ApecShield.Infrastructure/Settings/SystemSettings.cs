using System.Globalization;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Infrastructure.Settings;

/// <inheritdoc cref="ISystemSettings"/>
internal sealed class SystemSettings(SettingsCache cache) : ISystemSettings
{
    public async Task<string> GetAsync(string key, CancellationToken cancellationToken)
    {
        var definition = SettingKeys.Find(key) ?? throw new ArgumentException($"Unknown setting '{key}'.", nameof(key));
        var stored = await cache.SettingsAsync(cancellationToken);
        return stored.TryGetValue(key, out var value) && value.Length > 0 ? value : definition.Default;
    }

    public async Task<int?> GetIntAsync(string key, CancellationToken cancellationToken) =>
        int.TryParse(await GetAsync(key, cancellationToken), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    public async Task<bool> GetBoolAsync(string key, CancellationToken cancellationToken) =>
        bool.TryParse(await GetAsync(key, cancellationToken), out var value) && value;

    public void Invalidate() => cache.Invalidate();
}
