using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Settings;

/// <summary>
/// Stored settings and flags, cached in memory for <c>Settings:CacheSeconds</c> and dropped on every change made through
/// this instance. The tables hold no personal data and sit outside row-level security.
/// </summary>
internal sealed class SettingsCache(IServiceScopeFactory scopes, IMemoryCache cache, IOptions<SettingsOptions> options)
{
    private const string SettingsKey = "apec:settings";
    private const string FlagsKey = "apec:features";

    public async Task<IReadOnlyDictionary<string, string>> SettingsAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(SettingsKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(options.Value.CacheSeconds);
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
            return (IReadOnlyDictionary<string, string>)await db.SystemSettings.AsNoTracking()
                .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.Ordinal, cancellationToken);
        }) ?? new Dictionary<string, string>(StringComparer.Ordinal);

    public async Task<IReadOnlyDictionary<string, bool>> FlagsAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(FlagsKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(options.Value.CacheSeconds);
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
            return (IReadOnlyDictionary<string, bool>)await db.FeatureFlags.AsNoTracking()
                .ToDictionaryAsync(f => f.Name, f => f.Enabled, StringComparer.Ordinal, cancellationToken);
        }) ?? new Dictionary<string, bool>(StringComparer.Ordinal);

    public void Invalidate()
    {
        cache.Remove(SettingsKey);
        cache.Remove(FlagsKey);
    }
}
