namespace ApecShield.Application.Features.Settings;

/// <summary>
/// Business details for the footer and <c>/about</c> (spec §14 #16), as configured by the Admin — never invented. Empty
/// strings are details the Admin has not entered yet.
/// </summary>
public sealed record PublicInfoDto(string CollegeName, string LegalName, string Address, string Bin, string ContactEmail,
    string ContactPhone, string DataProtectionContact, string? LogoFileId, string TimeZone, int PrivacyPolicyVersion,
    string ShortName = "", string DpoName = "", string DpoEmail = "", string SupportEmail = "", int TermsVersion = 0);
