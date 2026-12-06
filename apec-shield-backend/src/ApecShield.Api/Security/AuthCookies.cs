using ApecShield.Application.Features.Auth;
using ApecShield.Application.Features.Compliance;

namespace ApecShield.Api.Security;

/// <summary>
/// Names and flags of the authentication cookies. Every credential cookie is HttpOnly, Secure,
/// SameSite=Strict and host-only (no Domain); tokens never appear in response bodies.
/// </summary>
internal static class AuthCookies
{
    public const string Access = CookieRegistry.Access;
    public const string Refresh = CookieRegistry.Refresh;
    public const string MfaTicket = CookieRegistry.MfaTicket;

    /// <summary>The refresh token and MFA ticket are only sent to the auth endpoints.</summary>
    public const string AuthPath = "/api/v1/auth";

    public static void Write(HttpResponse response, AuthSession session)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(session);

        if (session.AccessToken is { } access)
        {
            response.Cookies.Append(Access, access, Options("/", session.AccessTokenExpiresAt));
        }

        if (session.RefreshToken is { } refresh)
        {
            response.Cookies.Append(Refresh, refresh, Options(AuthPath, session.RefreshTokenExpiresAt));
        }

        if (session.MfaTicket is { } ticket)
        {
            response.Cookies.Append(MfaTicket, ticket, Options(AuthPath, session.MfaTicketExpiresAt));
        }
        else if (session.AccessToken is not null)
        {
            // The second factor is done (or not needed): the ticket must not be replayable.
            response.Cookies.Delete(MfaTicket, Options(AuthPath, expires: null));
        }
    }

    public static void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(Access, Options("/", expires: null));
        response.Cookies.Delete(Refresh, Options(AuthPath, expires: null));
        response.Cookies.Delete(MfaTicket, Options(AuthPath, expires: null));
    }

    private static CookieOptions Options(string path, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = path,
        Expires = expires,
        IsEssential = true, // strictly necessary for the service (no consent required)
    };
}
