namespace ApecShield.Infrastructure.Identity.Tokens;

/// <summary>Claim names used in access tokens (short JWT names; inbound claim mapping is disabled).</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string Language = "lang";
    public const string SecurityStamp = "sstamp";
    public const string TokenId = "jti";

    /// <summary>Present only on limited sessions: <c>password_change</c> or <c>mfa_enroll</c>.</summary>
    public const string Scope = "scope";

    /// <summary>Authentication methods; contains <c>mfa</c> when the second factor was verified.</summary>
    public const string AuthenticationMethod = "amr";

    public const string ScopePasswordChange = "password_change";
    public const string ScopeMfaEnroll = "mfa_enroll";
    public const string MethodMfa = "mfa";
    public const string MethodSingleFactor = "pwd";
}
