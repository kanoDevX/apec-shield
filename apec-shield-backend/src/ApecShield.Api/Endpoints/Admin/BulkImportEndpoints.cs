using ApecShield.Api.Security;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Admin.BulkImport;
using Microsoft.AspNetCore.Http.Features;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>Bulk student import: upload → dry-run report → confirm → one-time credential slip.</summary>
internal static class BulkImportEndpoints
{
    /// <summary>The file itself may be 5 MB (enforced by the reader); this bounds the multipart envelope.</summary>
    private const long MaxRequestBytes = 6 * 1024 * 1024;

    public static void MapBulkImportEndpoints(this RouteGroupBuilder admin)
    {
        var import = admin.MapGroup("/students/import");

        // Antiforgery is validated by AntiforgeryFilter like every unsafe call.
        import.MapPost("/", PreviewAsync).DisableAntiforgery().RequireRateLimiting(RateLimiting.Upload);

        import.MapPost("/{importId:guid}/confirm", async (Guid importId, string? slipLanguage,
                IBulkStudentImportService service, CancellationToken ct) =>
            (await service.ConfirmAsync(importId, slipLanguage ?? "en", ct)).ToHttp());

        import.MapGet("/slips/{token:guid}", (Guid token, HttpContext http, IBulkStudentImportService service) =>
        {
            var result = service.TakeSlip(token); // works once, expires after 10 minutes
            if (!result.IsSuccess)
            {
                return result.Error.ToProblem();
            }

            http.Response.Headers.CacheControl = "no-store";
            return TypedResults.File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
        }).RequireRateLimiting(RateLimiting.Export);
    }

    private static async Task<IResult> PreviewAsync(HttpContext http, IBulkStudentImportService service, CancellationToken ct)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = MaxRequestBytes;
        }

        if (!http.Request.HasFormContentType)
        {
            return Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]).ToProblem();
        }

        var form = await http.Request.ReadFormAsync(ct);
        if (form.Files.GetFile("file") is not { Length: > 0 } file)
        {
            return Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]).ToProblem();
        }

        await using var stream = file.OpenReadStream();
        return (await service.PreviewAsync(stream, file.FileName, ct)).ToHttp();
    }
}
