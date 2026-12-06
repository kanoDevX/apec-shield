using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Admin.Users;
using ApecShield.Application.Features.Compliance;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>
/// <c>/admin/legal/{kind}</c> — legal texts in Markdown, publishing a version (privacy, terms: everyone accepts again) —
/// and <c>/admin/guardian-consents</c> — minors' guardian consents (spec §14 #01, #02, #04, #17). Everything is audited.
/// </summary>
internal static class AdminComplianceEndpoints
{
    public static void MapAdminComplianceEndpoints(this RouteGroupBuilder admin)
    {
        var legal = admin.MapGroup("/legal/{kind}").WithTags("Admin compliance");
        legal.MapGet("/", async (string kind, ILegalDocumentService service, CancellationToken ct) =>
            LegalKinds.TryParse(kind, out var parsed) ? TypedResults.Ok(await service.ListAsync(parsed, ct)) : UnknownKind());
        legal.MapPut("/{version:int}/{language}", async (string kind, int version, string language, SaveLegalDocumentRequest request,
                ILegalDocumentService service, CancellationToken ct) =>
                LegalKinds.TryParse(kind, out var parsed) ? (await service.SaveAsync(parsed, version, language, request, ct)).ToHttp() : UnknownKind())
            .Validate<SaveLegalDocumentRequest>();
        legal.MapPost("/{version:int}/publish", async (string kind, int version, ILegalDocumentService service, CancellationToken ct) =>
            LegalKinds.TryParse(kind, out var parsed) ? (await service.PublishAsync(parsed, version, ct)).ToHttp() : UnknownKind());

        var guardians = admin.MapGroup("/guardian-consents").WithTags("Admin compliance");
        guardians.MapGet("/missing", async (IGuardianConsentService service, CancellationToken ct) =>
            TypedResults.Ok(await service.MissingAsync(ct)));
        guardians.MapGet("/{studentId:guid}", async (Guid studentId, IGuardianConsentService service, CancellationToken ct) =>
            (await service.GetAsync(studentId, ct)).ToHttp());
        guardians.MapPut("/{studentId:guid}", async (Guid studentId, RecordGuardianConsentRequest request, IGuardianConsentService service,
                CancellationToken ct) => (await service.RecordAsync(studentId, request, ct)).ToHttp())
            .Validate<RecordGuardianConsentRequest>();
        guardians.MapPost("/{studentId:guid}/revoke", async (Guid studentId, ReasonRequest request, IGuardianConsentService service,
                CancellationToken ct) => (await service.RevokeAsync(studentId, request.Reason, ct)).ToHttp())
            .Validate<ReasonRequest>();
        guardians.MapPost("/import", async (HttpContext http, IGuardianConsentService service, CancellationToken ct) =>
            {
                if (!http.Request.HasFormContentType || (await http.Request.ReadFormAsync(ct)).Files.GetFile("file") is not { } file)
                {
                    return Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]).ToProblem();
                }

                await using var stream = file.OpenReadStream();
                return (await service.ImportAsync(stream, ct)).ToHttp();
            })
            .DisableAntiforgery().RequireRateLimiting(Security.RateLimiting.Upload);
    }

    private static IResult UnknownKind() => Error.NotFound(ComplianceErrors.LegalKindUnknown).ToProblem();
}
