using ApecShield.Domain.Common;
using Microsoft.AspNetCore.Identity;
using PersonalDataAttribute = ApecShield.Domain.Common.PersonalDataAttribute;

namespace ApecShield.Infrastructure.Identity;

/// <summary>Platform account (Admin, Teacher or Student). Email is optional: students may have none.</summary>
public sealed class AppUser : IdentityUser<Guid>, IAuditable
{
    [PersonalData(Purpose = "Identify the person on tests, grades and official documents", Retention = "while the account exists; anonymised on erasure or after Retention.DeactivatedAccountYears")]
    public string FullName { get; set; } = string.Empty;

    [PersonalData(Purpose = "Show the platform and e-mails in the person's language", Retention = "while the account exists")]
    public ContentLanguage PreferredLanguage { get; set; } = ContentLanguage.En;

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// The student is under 18 (spec §14 #17), set by the Admin. No birth date is stored. A minor signs in only while a
    /// guardian consent is on file.
    /// </summary>
    [PersonalData(Purpose = "Require a guardian consent before a minor signs in", Retention = "while the account exists")]
    public bool IsMinor { get; set; }

    /// <summary>Mirror of the student's <c>GuardianConsent.ConsentOnFile</c>, kept by the guardian consent service.</summary>
    public bool GuardianConsentOnFile { get; set; }

    /// <summary>A minor without a guardian consent on file cannot sign in.</summary>
    public bool BlockedByGuardianConsent => IsMinor && !GuardianConsentOnFile;

    /// <summary>Set for accounts created by the Admin; the user must choose a new password on first login.</summary>
    public bool MustChangePassword { get; set; } = true;

    [PersonalData(Purpose = "Account security and inactive-account review", Retention = "while the account exists")]
    public DateTimeOffset? LastLoginAt { get; set; }

    /// <summary>When the account was last deactivated; retention anonymises it after <c>Retention.DeactivatedAccountYears</c>.</summary>
    public DateTimeOffset? DeactivatedAt { get; set; }

    /// <summary>Set once the personal data was erased (data request or retention); the row stays for official records.</summary>
    public DateTimeOffset? AnonymisedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
}
