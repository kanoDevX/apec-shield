using ApecShield.Domain.Common;

namespace ApecShield.Domain.Settings;

/// <summary>A stored feature flag (F17). Flags without a row use their default.</summary>
public sealed class FeatureFlag
{
    private FeatureFlag()
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    public bool Enabled { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static FeatureFlag Create(string name, bool enabled, Guid? updatedBy, DateTimeOffset now) => new()
    {
        Name = Guard.NotBlank(name, "FEATURE_NAME_INVALID", DomainLimits.SettingKey),
        Enabled = enabled,
        UpdatedBy = updatedBy,
        UpdatedAt = now,
    };

    public void Set(bool enabled, Guid? updatedBy, DateTimeOffset now)
    {
        Enabled = enabled;
        UpdatedBy = updatedBy;
        UpdatedAt = now;
    }
}
