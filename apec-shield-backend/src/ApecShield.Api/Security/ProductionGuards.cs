namespace ApecShield.Api.Security;

/// <summary>Start-up checks for settings that are only dangerous in production.</summary>
internal static class ProductionGuards
{
    /// <summary>Host filtering must name the real host(s) in production (prompt 08 §9).</summary>
    public static void EnsureSafeHostSettings(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!environment.IsProduction())
        {
            return;
        }

        var allowedHosts = configuration["AllowedHosts"];
        if (string.IsNullOrWhiteSpace(allowedHosts) 
            || allowedHosts.Split(';').Any(h => string.Equals(h.Trim(), "*", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("AllowedHosts must list the real host name(s) in Production, not '*'.");
        }
    }
}
