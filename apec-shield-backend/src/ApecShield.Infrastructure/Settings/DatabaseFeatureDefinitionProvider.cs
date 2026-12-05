using ApecShield.Application.Features.Settings;
using Microsoft.FeatureManagement;

namespace ApecShield.Infrastructure.Settings;

/// <summary>
/// Microsoft.FeatureManagement definitions from the <c>FeatureFlags</c> table (F17): a flag is on (filter
/// <c>AlwaysOn</c>) or off. Flags without a row use <see cref="FeatureNames.Defaults"/>; unknown names are off. The AI
/// flags are also off while the <c>Ai.Enabled</c> setting is false.
/// </summary>
internal sealed class DatabaseFeatureDefinitionProvider(SettingsCache cache) : IFeatureDefinitionProvider
{
    private static readonly FeatureFilterConfiguration[] On = [new() { Name = "AlwaysOn" }];

    public async Task<FeatureDefinition> GetFeatureDefinitionAsync(string featureName)
    {
        var stored = await cache.FlagsAsync(CancellationToken.None);
        return Definition(featureName, stored, await AiOnAsync());
    }

    public async IAsyncEnumerable<FeatureDefinition> GetAllFeatureDefinitionsAsync()
    {
        var stored = await cache.FlagsAsync(CancellationToken.None);
        var aiOn = await AiOnAsync();
        foreach (var name in FeatureNames.Defaults.Keys)
        {
            yield return Definition(name, stored, aiOn);
        }
    }

    public static bool IsOn(string name, IReadOnlyDictionary<string, bool> stored) =>
        stored.TryGetValue(name, out var enabled) ? enabled : FeatureNames.Defaults.GetValueOrDefault(name);

    private async Task<bool> AiOnAsync()
    {
        var settings = await cache.SettingsAsync(CancellationToken.None);
        return !settings.TryGetValue(SettingKeys.AiEnabled, out var value) || !bool.TryParse(value, out var on) || on;
    }

    private static FeatureDefinition Definition(string name, IReadOnlyDictionary<string, bool> stored, bool aiOn) => new()
    {
        Name = name,
        EnabledFor = FeatureNames.Defaults.ContainsKey(name) && IsOn(name, stored)
            && (aiOn || !name.StartsWith("Ai", StringComparison.Ordinal)) ? On : [],
    };
}
