namespace ApecShield.Application.Features.Auth;

public enum LoginStatus
{
    /// <summary>Full session issued.</summary>
    Ok = 0,

    /// <summary>Password accepted; a TOTP or recovery code is required (cookie <c>as_mfa</c>).</summary>
    MfaRequired = 1,

    /// <summary>Staff without MFA: a limited session that may only enroll an authenticator.</summary>
    MfaEnrollmentRequired = 2,

    /// <summary>Temporary password: a limited session that may only change the password.</summary>
    PasswordChangeRequired = 3,
}
