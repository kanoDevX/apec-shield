namespace ApecShield.Application.Features.Settings;

/// <summary>
/// Typed, cached read access to the system settings (F17). Values are cached in memory and the cache is invalidated on
/// every change made through this instance; other API instances see a change within <c>Settings:CacheSeconds</c>.
/// </summary>
public interface ISystemSettings
{
    /// <summary>The stored value, or the definition's default. Empty means "not set".</summary>
    Task<string> GetAsync(string key, CancellationToken cancellationToken);

    Task<int?> GetIntAsync(string key, CancellationToken cancellationToken);

    Task<bool> GetBoolAsync(string key, CancellationToken cancellationToken);

    /// <summary>Drops the cached values (after a change).</summary>
    void Invalidate();
}
