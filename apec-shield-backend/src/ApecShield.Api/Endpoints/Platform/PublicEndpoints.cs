using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;

namespace ApecShield.Api.Endpoints.Platform;

/// <summary>
/// Anonymous pages (spec §14 #01, #16): the privacy notice in force and the college's business details, both written by
/// the Admin. Rate-limited per client address.
/// </summary>
internal static class PublicEndpoints
{
    public static RouteGroupBuilder MapPublicEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/about", async (ISettingsService settings, CancellationToken ct) => TypedResults.Ok(await settings.PublicInfoAsync(ct)))
            .AllowAnonymous().RequireRateLimiting(RateLimiting.PublicInfo).WithTags("Public");
        v1.MapGet("/legal/privacy", async (string? lang, int? version, ILegalDocumentService legal, CancellationToken ct) =>
                (await legal.GetAsync(LegalDocumentKind.Privacy, LanguageCodes.IsSupported(lang) ? lang! : LanguageCodes.English, version, ct))
                .ToHttp())
            .AllowAnonymous().RequireRateLimiting(RateLimiting.PublicInfo).WithTags("Public");
        return v1;
    }
}
