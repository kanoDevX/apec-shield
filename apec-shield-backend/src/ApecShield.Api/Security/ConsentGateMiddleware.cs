using ApecShield.Api.Endpoints;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;

namespace ApecShield.Api.Security;

/// <summary>
/// Re-consent (F19): while a privacy notice version is in force that the signed-in user has not accepted, the API answers
/// <c>403 CONSENT_REQUIRED</c> — except for signing in and out, reading the notice, giving consent, and an exam already in
/// progress (a policy change never interrupts a running attempt).
/// </summary>
internal sealed class ConsentGateMiddleware(RequestDelegate next)
{
    private static readonly string[] Exempt =
    [
        "/auth", "/setup", "/me/consent", "/legal", "/about", "/features", "/me/attempts", "/data-exports", "/ai/callbacks",
    ];

    public async Task InvokeAsync(HttpContext context, IConsentService consent)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.User.UserId() is { } userId && context.User.IsFullSession() && RequiresConsentCheck(context.Request.Path)
            && await consent.IsRequiredAsync(userId, context.RequestAborted))
        {
            await Error.Forbidden(ComplianceErrors.ConsentRequired).ToProblem().ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    private static bool RequiresConsentCheck(PathString path) =>
        path.StartsWithSegments(ApiRoutes.V1Prefix, StringComparison.OrdinalIgnoreCase, out var rest)
        && !Exempt.Any(prefix => rest.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));
}
