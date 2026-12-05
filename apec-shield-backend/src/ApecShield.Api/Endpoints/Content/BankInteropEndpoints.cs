using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Interop;
using ApecShield.Application.Features.Settings;
using Microsoft.AspNetCore.Http.Features;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>
/// Question import (preview report, then confirmed import in one transaction) and export (BE10 §4). The file field is
/// <c>file</c>; <c>format</c> is one of <c>ApecJson</c>, <c>MoodleXml</c>, <c>Gift</c>, <c>Aiken</c>, <c>Qti21</c>.
/// </summary>
internal static class BankInteropEndpoints
{
    /// <summary>The file may be 10 MB (enforced by the reader); this bounds the multipart envelope.</summary>
    private const long MaxRequestBytes = 11 * 1024 * 1024;

    public static void MapBankInteropEndpoints(this RouteGroupBuilder bank)
    {
        // Antiforgery is validated by AntiforgeryFilter like every unsafe call.
        bank.MapPost("/import/preview", async (string? format, HttpContext http, IQuestionInteropService service, CancellationToken ct) =>
            {
                var upload = await ReadAsync(http, format, ct);
                if (!upload.IsSuccess)
                {
                    return upload.Error.ToProblem();
                }

                await using var stream = upload.Value.File.OpenReadStream();
                return (await service.PreviewAsync(upload.Value.Format, stream, upload.Value.File.Length, ct)).ToHttp();
            })
            .DisableAntiforgery()
            .RequireRateLimiting(RateLimiting.Upload);

        bank.MapPost("/import", async (string? format, Guid categoryId, bool? createSubcategories, HttpContext http,
                IQuestionInteropService service, CancellationToken ct) =>
            {
                var upload = await ReadAsync(http, format, ct);
                if (!upload.IsSuccess)
                {
                    return upload.Error.ToProblem();
                }

                await using var stream = upload.Value.File.OpenReadStream();
                return (await service.ImportAsync(upload.Value.Format, stream, upload.Value.File.Length, categoryId,
                    createSubcategories ?? true, ct)).ToHttp();
            })
            .DisableAntiforgery()
            .RequireRateLimiting(RateLimiting.Upload);

        bank.MapGet("/categories/{id:guid}/export", async (Guid id, string? format, bool? includeSubcategories, HttpContext http,
                IQuestionInteropService service, CancellationToken ct) =>
            {
                // Without a format the native, lossless APEC JSON is exported.
                if ((format is null ? QuestionFormat.ApecJson : Parse(format)) is not { } parsed)
                {
                    return FormatError().ToProblem();
                }

                var result = await service.ExportAsync(id, includeSubcategories ?? true, parsed, ct);
                if (!result.IsSuccess)
                {
                    return result.Error.ToProblem();
                }

                http.Response.Headers.CacheControl = "no-store";
                return TypedResults.File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
            })
            .RequireRateLimiting(RateLimiting.Export);
    }

    private static async Task<Result<(QuestionFormat Format, IFormFile File)>> ReadAsync(HttpContext http, string? format, CancellationToken ct)
    {
        if (Parse(format) is not { } parsed)
        {
            return FormatError();
        }

        if (parsed == QuestionFormat.Qti21
            && !await http.RequestServices.GetRequiredService<IFeatureFlagService>().IsEnabledAsync(FeatureNames.QtiImport, ct))
        {
            return Error.Forbidden(FeatureNames.DisabledCode); // F17: QTI import switched off
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = MaxRequestBytes;
        }

        if (!http.Request.HasFormContentType)
        {
            return Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]);
        }

        var form = await http.Request.ReadFormAsync(ct);
        return form.Files.GetFile("file") is { Length: > 0 } file
            ? (parsed, file)
            : Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]);
    }

    /// <summary>Names only (no numbers), case-insensitive.</summary>
    private static QuestionFormat? Parse(string? format) =>
        !string.IsNullOrWhiteSpace(format) && !char.IsDigit(format.Trim()[0])
        && Enum.TryParse<QuestionFormat>(format.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;

    private static Error FormatError() => Error.Validation("IMPORT_FORMAT_INVALID", [new FieldError("format", "INVALID")]);
}
