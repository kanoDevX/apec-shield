using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Auth;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ApecShield.Api.Endpoints.Auth;

/// <summary><c>/api/v1/auth</c>: login, MFA, password change, session refresh and the current user.</summary>
internal static class AuthEndpoints
{
    private static readonly TimeSpan LoginRetryAfter = TimeSpan.FromMinutes(1);

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder v1)
    {
        var auth = v1.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/csrf", IssueCsrf).AllowAnonymous();

        auth.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(RateLimiting.Login).Validate<LoginRequest>();
        auth.MapPost("/mfa/verify", VerifyMfaAsync).AllowAnonymous().RequireRateLimiting(RateLimiting.Mfa)
            .Validate<MfaVerifyRequest>();
        auth.MapPost("/mfa/setup", BeginMfaSetupAsync).RequireAuthorization(AuthPolicies.MfaEnrollment);
        auth.MapPost("/mfa/enable", EnableMfaAsync).RequireAuthorization(AuthPolicies.MfaEnrollment)
            .RequireRateLimiting(RateLimiting.Mfa).Validate<MfaEnableRequest>();
        auth.MapPost("/change-password", ChangePasswordAsync).RequireAuthorization(AuthPolicies.PasswordChange)
            .Validate<ChangePasswordRequest>();
        auth.MapPost("/refresh", RefreshAsync).AllowAnonymous();
        auth.MapPost("/logout", LogoutAsync).AllowAnonymous();

        auth.MapGet("/me", GetMeAsync).RequireAuthorization(AuthPolicies.AnySession);
        auth.MapPatch("/me/preferences", UpdatePreferencesAsync).RequireAuthorization(AuthPolicies.FullSession)
            .Validate<UpdatePreferencesRequest>();

        return v1;
    }

    private static NoContent IssueCsrf(HttpContext http, IAntiforgery antiforgery)
    {
        antiforgery.IssueTokens(http);
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.NoContent();
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, HttpContext http, IAuthService auth,
        ClientContextFactory clients, CancellationToken cancellationToken)
    {
        var result = await auth.LoginAsync(request, clients.Create(http), cancellationToken);
        return Complete(http, result);
    }

    private static async Task<IResult> VerifyMfaAsync(MfaVerifyRequest request, HttpContext http, IAuthService auth,
        ClientContextFactory clients, CancellationToken cancellationToken)
    {
        var ticket = http.Request.Cookies[AuthCookies.MfaTicket];
        var result = await auth.VerifyMfaAsync(ticket, request, clients.Create(http), cancellationToken);
        return Complete(http, result);
    }

    private static async Task<IResult> BeginMfaSetupAsync(HttpContext http, IAuthService auth, CancellationToken cancellationToken)
    {
        var result = await auth.BeginMfaSetupAsync(http.User.RequiredUserId(), cancellationToken);
        return NoStore(http, result.ToHttp());
    }

    private static async Task<IResult> EnableMfaAsync(MfaEnableRequest request, HttpContext http, IAuthService auth,
        ClientContextFactory clients, CancellationToken cancellationToken)
    {
        var result = await auth.EnableMfaAsync(http.User.RequiredUserId(), request, clients.Create(http), cancellationToken);
        if (!result.IsSuccess)
        {
            return result.Error.ToProblem();
        }

        AuthCookies.Write(http.Response, result.Value.Session);
        return NoStore(http, TypedResults.Ok(result.Value.Response)); // recovery codes are shown exactly once
    }

    private static async Task<IResult> ChangePasswordAsync(ChangePasswordRequest request, HttpContext http, IAuthService auth,
        ClientContextFactory clients, CancellationToken cancellationToken)
    {
        var result = await auth.ChangePasswordAsync(http.User.RequiredUserId(), http.User.HasVerifiedMfa(), request,
            clients.Create(http), cancellationToken);
        return Complete(http, result);
    }

    private static async Task<IResult> RefreshAsync(HttpContext http, IAuthService auth, ClientContextFactory clients,
        CancellationToken cancellationToken)
    {
        var result = await auth.RefreshAsync(http.Request.Cookies[AuthCookies.Refresh], clients.Create(http), cancellationToken);
        if (!result.IsSuccess)
        {
            AuthCookies.Clear(http.Response);
        }

        return Complete(http, result);
    }

    private static async Task<NoContent> LogoutAsync(HttpContext http, IAuthService auth, IAntiforgery antiforgery,
        CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(http.Request.Cookies[AuthCookies.Refresh], http.User.UserId(), cancellationToken);
        AuthCookies.Clear(http.Response);
        antiforgery.IssueTokens(http);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetMeAsync(HttpContext http, IAuthService auth, CancellationToken cancellationToken)
    {
        var result = await auth.GetMeAsync(http.User.RequiredUserId(), http.User.Scope(), cancellationToken);
        return NoStore(http, result.ToHttp());
    }

    private static async Task<IResult> UpdatePreferencesAsync(UpdatePreferencesRequest request, HttpContext http,
        IAuthService auth, CancellationToken cancellationToken)
    {
        var result = await auth.UpdatePreferencesAsync(http.User.RequiredUserId(), request, cancellationToken);
        return result.ToHttp();
    }

    /// <summary>Writes the session cookies and returns only the public part of the outcome.</summary>
    private static IResult Complete(HttpContext http, Result<AuthOutcome> result)
    {
        if (!result.IsSuccess)
        {
            if (result.Error.Type == ErrorType.TooManyRequests)
            {
                RateLimiting.SetRetryAfter(http.Response, LoginRetryAfter);
            }

            return result.Error.ToProblem();
        }

        AuthCookies.Write(http.Response, result.Value.Session);
        return NoStore(http, TypedResults.Ok(result.Value.Response));
    }

    private static IResult NoStore(HttpContext http, IResult result)
    {
        http.Response.Headers.CacheControl = "no-store";
        return result;
    }
}
