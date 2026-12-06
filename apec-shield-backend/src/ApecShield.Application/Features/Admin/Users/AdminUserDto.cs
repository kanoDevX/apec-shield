namespace ApecShield.Application.Features.Admin.Users;

public sealed record AdminUserDto(
    Guid Id,
    string UserName,
    string FullName,
    string Role,
    string PreferredLanguage,
    bool IsActive,
    bool IsLockedOut,
    bool MfaEnabled,
    bool MustChangePassword,
    Guid? GroupId,
    string? GroupName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt,
    bool IsMinor = false,
    bool GuardianConsentOnFile = false,
    bool CanSignIn = true);
