using ApecShield.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace ApecShield.Infrastructure.Identity;

/// <summary>Platform account (Admin, Teacher or Student). Email is optional: students may have none.</summary>
public sealed class AppUser : IdentityUser<Guid>, IAuditable
{
    public string FullName { get; set; } = string.Empty;

    public ContentLanguage PreferredLanguage { get; set; } = ContentLanguage.En;

    public bool IsActive { get; set; } = true;

    /// <summary>Set for accounts created by the Admin; the user must choose a new password on first login.</summary>
    public bool MustChangePassword { get; set; } = true;

    public DateTimeOffset? LastLoginAt { get; set; }

    /// <summary>When the account was last deactivated; retention anonymises it after <c>Retention.DeactivatedAccountYears</c>.</summary>
    public DateTimeOffset? DeactivatedAt { get; set; }

    /// <summary>Set once the personal data was erased (data request or retention); the row stays for official records.</summary>
    public DateTimeOffset? AnonymisedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }
}
