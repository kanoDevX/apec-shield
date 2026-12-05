using System.ComponentModel.DataAnnotations;

namespace ApecShield.Infrastructure.Options;

/// <summary>Caching of system settings and feature flags (F17). Section <c>Settings</c>.</summary>
public sealed class SettingsOptions
{
    public const string SectionName = "Settings";

    /// <summary>How long another instance may serve a value changed elsewhere.</summary>
    [Range(1, 3600)]
    public int CacheSeconds { get; set; } = 30;
}
