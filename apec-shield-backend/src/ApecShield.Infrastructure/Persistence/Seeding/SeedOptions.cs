namespace ApecShield.Infrastructure.Persistence.Seeding;

/// <summary>Development-only demo data. Ignored outside the Development environment.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>Creates demo teachers, students, a group and a module (passwords printed once to the console).</summary>
    public bool DemoData { get; init; }

    /// <summary>Applies pending migrations at start-up (Development only).</summary>
    public bool MigrateOnStartup { get; init; }
}
