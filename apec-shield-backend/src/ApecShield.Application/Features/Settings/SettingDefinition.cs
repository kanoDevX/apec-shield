namespace ApecShield.Application.Features.Settings;

/// <summary>
/// A system setting: its type, default (an empty default means "use the host configuration"), range for integers, and
/// whether it may be shown on public pages (<c>/about</c>).
/// </summary>
public sealed record SettingDefinition(string Key, SettingKind Kind, string Default, int Min = 0, int Max = int.MaxValue,
    bool IsPublic = false, int MaxLength = 200);
