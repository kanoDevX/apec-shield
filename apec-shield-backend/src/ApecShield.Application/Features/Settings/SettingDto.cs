namespace ApecShield.Application.Features.Settings;

public sealed record SettingDto(string Key, SettingKind Kind, string Value, string Default, bool IsDefault, bool IsPublic,
    DateTimeOffset? UpdatedAt);
