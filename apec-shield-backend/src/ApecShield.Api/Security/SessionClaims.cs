using System.Security.Claims;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Features.Auth;
using ApecShield.Infrastructure.Identity.Tokens;

namespace ApecShield.Api.Security;

/// <summary>Reads the APEC Shield access-token claims from a principal.</summary>
internal static class SessionClaims
{
    public static Guid? UserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(AuthClaims.Subject), out var id) ? id : null;

    public static Guid RequiredUserId(this ClaimsPrincipal principal) =>
        principal.UserId() ?? throw new InvalidOperationException("Authenticated principal has no subject.");

    public static string? Role(this ClaimsPrincipal principal) => principal.FindFirstValue(AuthClaims.Role);

    public static bool HasRole(this ClaimsPrincipal principal, string role) =>
        string.Equals(principal.Role(), role, StringComparison.Ordinal);

    public static bool HasVerifiedMfa(this ClaimsPrincipal principal) =>
        principal.HasClaim(AuthClaims.AuthenticationMethod, AuthClaims.MethodMfa);

    public static SessionScope Scope(this ClaimsPrincipal principal) => principal.FindFirstValue(AuthClaims.Scope) switch
    {
        null => SessionScope.Full,
        AuthClaims.ScopePasswordChange => SessionScope.PasswordChange,
        AuthClaims.ScopeMfaEnroll => SessionScope.MfaEnroll,
        _ => throw new InvalidOperationException("Unknown session scope."),
    };

    /// <summary>
    /// A full session: no limited scope, and staff (Admin/Teacher) have verified the second factor.
    /// MFA is mandatory for staff (spec §10 #08).
    /// </summary>
    public static bool IsFullSession(this ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(c => string.Equals(c.Type, AuthClaims.Scope, StringComparison.Ordinal)))
        {
            return false;
        }

        return principal.Role() switch
        {
            Roles.Student => true,
            Roles.Teacher or Roles.Admin => principal.HasVerifiedMfa(),
            _ => false,
        };
    }

    public static bool IsStaff(this ClaimsPrincipal principal) => principal.Role() is Roles.Teacher or Roles.Admin;
}
