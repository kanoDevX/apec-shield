using ApecShield.Domain.Common;

namespace ApecShield.Domain.Settings;

/// <summary>A stored system setting (F17). Keys and their types are defined in the application layer; absent keys use defaults.</summary>
public sealed class SystemSetting
{
    private SystemSetting()
    {
        Key = string.Empty;
        Value = string.Empty;
    }

    public string Key { get; private set; }

    public string Value { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static SystemSetting Create(string key, string value, Guid? updatedBy, DateTimeOffset now) => new()
    {
        Key = Guard.NotBlank(key, "SETTING_KEY_INVALID", DomainLimits.SettingKey),
        Value = Guard.Optional(value, "SETTING_VALUE_TOO_LONG", DomainLimits.SettingValue) ?? string.Empty,
        UpdatedBy = updatedBy,
        UpdatedAt = now,
    };

    public void Set(string value, Guid? updatedBy, DateTimeOffset now)
    {
        Value = Guard.Optional(value, "SETTING_VALUE_TOO_LONG", DomainLimits.SettingValue) ?? string.Empty;
        UpdatedBy = updatedBy;
        UpdatedAt = now;
    }
}
