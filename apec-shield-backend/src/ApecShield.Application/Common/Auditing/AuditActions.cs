namespace ApecShield.Application.Common.Auditing;

/// <summary>Stable audit action codes.</summary>
public static class AuditActions
{
    public const string LoginSucceeded = "LOGIN_SUCCEEDED";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string AccountLockedOut = "ACCOUNT_LOCKED_OUT";
    public const string MfaEnabled = "MFA_ENABLED";
    public const string MfaReset = "MFA_RESET";
    public const string MfaFailed = "MFA_FAILED";
    public const string RecoveryCodeUsed = "MFA_RECOVERY_CODE_USED";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string PasswordReset = "PASSWORD_RESET";
    public const string RefreshTokenReuse = "REFRESH_TOKEN_REUSE";
    public const string Logout = "LOGOUT";
    public const string AdminBootstrapped = "ADMIN_BOOTSTRAPPED";
    public const string UserCreated = "USER_CREATED";
    public const string UserUpdated = "USER_UPDATED";
    public const string UserDeactivated = "USER_DEACTIVATED";
    public const string UserReactivated = "USER_REACTIVATED";
    public const string UserUnlocked = "USER_UNLOCKED";
    public const string StudentsBulkImported = "STUDENTS_BULK_IMPORTED";
    public const string GroupCreated = "GROUP_CREATED";
    public const string GroupUpdated = "GROUP_UPDATED";
    public const string GroupArchived = "GROUP_ARCHIVED";
    public const string GroupMembersChanged = "GROUP_MEMBERS_CHANGED";
    public const string ModuleOwnershipTransferred = "MODULE_OWNERSHIP_TRANSFERRED";
}
