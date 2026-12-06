using System.Globalization;
using System.Net.Mail;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Infrastructure.Settings;

/// <summary>Validates and normalises a setting value for its kind. Returns an error code, or <see langword="null"/>.</summary>
internal static class SettingValues
{
    public const string InvalidCode = "SETTING_VALUE_INVALID";
    public const string OutOfRangeCode = "SETTING_VALUE_OUT_OF_RANGE";

    public static string? Normalize(SettingDefinition definition, string value, out string normalized)
    {
        ArgumentNullException.ThrowIfNull(definition);
        normalized = value.Trim();
        if (normalized.Length > definition.MaxLength || normalized.Any(char.IsControl))
        {
            return InvalidCode;
        }

        switch (definition.Kind)
        {
            case SettingKind.Number:
                if (!int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                {
                    return InvalidCode;
                }

                normalized = number.ToString(CultureInfo.InvariantCulture);
                return number < definition.Min || number > definition.Max ? OutOfRangeCode : null;
            case SettingKind.Boolean:
                if (!bool.TryParse(normalized, out var flag))
                {
                    return InvalidCode;
                }

                normalized = flag ? "true" : "false";
                return null;
            case SettingKind.Id:
                if (!Guid.TryParse(normalized, out var id) || id == Guid.Empty)
                {
                    return InvalidCode;
                }

                normalized = id.ToString("D");
                return null;
            case SettingKind.TimeZone:
                return TimeZoneInfo.TryFindSystemTimeZoneById(normalized, out _) ? null : InvalidCode;
            case SettingKind.Bin:
                return normalized.Length == 12 && normalized.All(char.IsAsciiDigit) ? null : InvalidCode;
            case SettingKind.Email:
                return MailAddress.TryCreate(normalized, out var address) && string.Equals(address.Address, normalized, StringComparison.Ordinal)
                    ? null
                    : InvalidCode;
            default:
                return null;
        }
    }
}
