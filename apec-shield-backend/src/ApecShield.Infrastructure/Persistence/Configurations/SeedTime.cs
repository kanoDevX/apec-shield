namespace ApecShield.Infrastructure.Persistence.Configurations;

/// <summary>A fixed creation time for reference rows seeded by migrations (model snapshots must be deterministic).</summary>
internal static class SeedTime
{
    public static readonly DateTimeOffset Value = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);
}
