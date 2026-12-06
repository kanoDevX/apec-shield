using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>Route names of the legal document kinds and the setting that names each kind's version in force.</summary>
public static class LegalKinds
{
    public static bool TryParse(string? value, out LegalDocumentKind kind)
    {
        kind = default;
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsDigit))
        {
            return false;
        }

        return Enum.TryParse(value, ignoreCase: true, out kind) && Enum.IsDefined(kind);
    }

    public static string VersionSetting(LegalDocumentKind kind) => kind switch
    {
        LegalDocumentKind.Terms => SettingKeys.TermsVersion,
        LegalDocumentKind.Cookies => SettingKeys.CookiesVersion,
        _ => SettingKeys.PrivacyPolicyVersion,
    };

    /// <summary>Kinds every user must accept (the cookie policy is information only).</summary>
    public static IReadOnlyList<LegalDocumentKind> RequireAcceptance { get; } = [LegalDocumentKind.Privacy, LegalDocumentKind.Terms];

    public static bool NeedsAcceptance(LegalDocumentKind kind) => kind is LegalDocumentKind.Privacy or LegalDocumentKind.Terms;
}
