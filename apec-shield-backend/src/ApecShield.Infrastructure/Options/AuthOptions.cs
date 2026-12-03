using System.ComponentModel.DataAnnotations;

namespace ApecShield.Infrastructure.Options;

/// <summary>Session lifetimes and MFA settings.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    [Range(1, 48)]
    public int StudentRefreshHours { get; set; } = 12;

    [Range(1, 30)]
    public int StaffRefreshDays { get; set; } = 7;

    /// <summary>Absolute limit for a refresh-token family, however often it is rotated.</summary>
    [Range(1, 90)]
    public int AbsoluteRefreshDays { get; set; } = 30;

    [Range(1, 15)]
    public int MfaTicketMinutes { get; set; } = 5;

    [Required]
    public string AuthenticatorIssuer { get; set; } = "APEC Shield";
}
