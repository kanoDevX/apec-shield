using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;

namespace ApecShield.Api.Security;

/// <summary>
/// CSRF protection (spec §10 #09): a secret HttpOnly cookie token (<c>as_csrf_c</c>) paired with a
/// request token that the SPA reads from the <c>XSRF-TOKEN</c> cookie and echoes in the
/// <c>X-XSRF-TOKEN</c> header on every unsafe request.
/// </summary>
/// <remarks>
/// Tokens are deliberately not bound to the signed-in user. The access token is short-lived, so
/// <c>/auth/refresh</c> and <c>/auth/logout</c> are often called after it expired, i.e. by an
/// anonymous principal; a user-bound token would then fail exactly when it is needed. Protection
/// comes from the cookie/request token pair (an attacker can neither read nor set either), the
/// custom header (forbidden cross-site without CORS, which is not enabled) and SameSite=Strict
/// on every credential cookie.
/// </remarks>
internal static class CsrfProtection
{
    public const string HeaderName = "X-XSRF-TOKEN";
    public const string CookieTokenName = Application.Features.Compliance.CookieRegistry.CsrfCookie;
    public const string RequestTokenCookieName = Application.Features.Compliance.CookieRegistry.CsrfRequestToken;

    private static readonly ClaimsPrincipal Unbound = new(new ClaimsIdentity());

    public static IServiceCollection AddApecAntiforgery(this IServiceCollection services) =>
        services.AddAntiforgery(options =>
        {
            options.HeaderName = HeaderName;
            options.Cookie.Name = CookieTokenName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
            options.Cookie.IsEssential = true;
            options.SuppressXFrameOptionsHeader = true; // SecurityHeadersMiddleware sends DENY
        });

    /// <summary>Issues the cookie token (if missing) and a fresh readable request-token cookie.</summary>
    public static void IssueTokens(this IAntiforgery antiforgery, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(context);

        var tokens = WithUnboundUser(context, () => antiforgery.GetAndStoreTokens(context));
        // The request token is not a credential: it is useless without the HttpOnly cookie token,
        // and the SPA must read it to send the header (double-submit pattern).
#pragma warning disable S3330
        context.Response.Cookies.Append(RequestTokenCookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false, // read by the SPA and copied into the X-XSRF-TOKEN header
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true,
        });
#pragma warning restore S3330
    }

    public static async Task<bool> IsValidAsync(this IAntiforgery antiforgery, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(context);

        var original = context.User;
        context.User = Unbound;
        try
        {
            return await antiforgery.IsRequestValidAsync(context);
        }
        finally
        {
            context.User = original;
        }
    }

    private static T WithUnboundUser<T>(HttpContext context, Func<T> action)
    {
        var original = context.User;
        context.User = Unbound;
        try
        {
            return action();
        }
        finally
        {
            context.User = original;
        }
    }
}
