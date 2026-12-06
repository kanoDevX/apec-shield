using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Notifications;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Api.Endpoints.Platform;

/// <summary>
/// Anonymous pages (spec §14 #01, #02, #04, #16, #18, #19): the published legal texts and their history, the cookie
/// registry, third-party notices, the college's business details and the e-mail unsubscribe link. Rate-limited per client
/// address; the legal texts may be cached for five minutes.
/// </summary>
internal static class PublicEndpoints
{
    private const string PublicCache = "public, max-age=300";

    public static RouteGroupBuilder MapPublicEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/about", async (ISettingsService settings, CancellationToken ct) => TypedResults.Ok(await settings.PublicInfoAsync(ct)))
            .AllowAnonymous().RequireRateLimiting(RateLimiting.PublicInfo).WithTags("Public");

        var legal = v1.MapGroup("/legal").AllowAnonymous().RequireRateLimiting(RateLimiting.PublicInfo).WithTags("Public");
        legal.MapGet("/cookies/registry", (HttpContext http, ILegalDocumentService service) =>
        {
            http.Response.Headers.CacheControl = PublicCache;
            return TypedResults.Ok(service.CookieRegistry());
        });
        legal.MapGet("/third-party", (HttpContext http) =>
        {
            http.Response.Headers.CacheControl = PublicCache;
            return TypedResults.Text(ThirdPartyNotices.Text.Value, "text/markdown; charset=utf-8");
        });
        legal.MapGet("/{kind}", async (string kind, string? lang, int? version, HttpContext http, ILegalDocumentService service,
            CancellationToken ct) =>
        {
            if (!LegalKinds.TryParse(kind, out var parsed))
            {
                return Error.NotFound(ComplianceErrors.LegalKindUnknown).ToProblem();
            }

            var result = await service.GetAsync(parsed, LanguageCodes.IsSupported(lang) ? lang! : LanguageCodes.English, version, ct);
            if (result.IsSuccess)
            {
                http.Response.Headers.CacheControl = PublicCache;
            }

            return result.ToHttp();
        });
        legal.MapGet("/{kind}/versions", async (string kind, HttpContext http, ILegalDocumentService service, CancellationToken ct) =>
        {
            if (!LegalKinds.TryParse(kind, out var parsed))
            {
                return Error.NotFound(ComplianceErrors.LegalKindUnknown).ToProblem();
            }

            http.Response.Headers.CacheControl = PublicCache;
            return TypedResults.Ok(await service.VersionsAsync(parsed, ct));
        });

        // One-click unsubscribe (RFC 8058). GET only shows a confirmation page — mail scanners prefetch links, so a GET never
        // changes anything. POST unsubscribes without signing in: protected by the signed token, not by a CSRF token.
        var email = v1.MapGroup("/email").AllowAnonymous().RequireRateLimiting(RateLimiting.PublicInfo).WithTags("Public");
        email.MapGet("/unsubscribe", (string? t, IEmailUnsubscribeService service) =>
            UnsubscribePage.Confirm(t, service.IsValid(t)));
        email.MapPost("/unsubscribe", async (string? t, IEmailUnsubscribeService service, CancellationToken ct) =>
            {
                var result = await service.UnsubscribeAsync(t, ct);
                return result.IsSuccess ? UnsubscribePage.Done() : UnsubscribePage.Invalid();
            })
            .WithMetadata(new SkipAntiforgeryAttribute()).DisableAntiforgery();
        return v1;
    }
}
