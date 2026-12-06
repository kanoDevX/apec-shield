using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace ApecShield.Api.Endpoints.Content;

internal static class FileEndpoints
{
    /// <summary>Envelope limit for a 2 MB image plus multipart overhead; the service enforces the exact limit.</summary>
    private const long MaxRequestBytes = 3 * 1024 * 1024;

    public const string RightsConfirmationRequired = "RIGHTS_CONFIRMATION_REQUIRED";

    public static void MapFileEndpoints(this RouteGroupBuilder v1)
    {
        var files = v1.MapGroup("/files").WithTags("Files");

        files.MapPost("/question-images", UploadAsync).RequireAuthorization(AuthPolicies.TeacherOnly).DisableAntiforgery()
            .RequireRateLimiting(RateLimiting.Upload);

        // Owner teacher, or a student whose attempt contains the question (checked by the service).
        files.MapGet("/{id:guid}", async (Guid id, HttpContext http, IQuestionImageService service, CancellationToken ct) =>
        {
            var result = await service.OpenAsync(id, ct);
            if (!result.IsSuccess)
            {
                return result.Error.ToProblem();
            }

            http.Response.Headers.CacheControl = "private, max-age=3600";
            http.Response.Headers[HeaderNames.ContentDisposition] = $"inline; filename=\"{result.Value.DownloadName}\"";
            return TypedResults.Stream(result.Value.Content, result.Value.ContentType);
        }).RequireAuthorization(AuthPolicies.FullSession);
    }

    private static async Task<IResult> UploadAsync(HttpContext http, IQuestionImageService service, CancellationToken ct)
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
        if (form.Files.GetFile("file") is not { } file)
        {
            return Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]).ToProblem();
        }

        // Spec §14 #19: the teacher confirms having the right to use the image (never pre-ticked in the UI).
        if (!bool.TryParse(form["rightsConfirmed"], out var confirmed) || !confirmed)
        {
            return Error.Validation(RightsConfirmationRequired, [new FieldError("rightsConfirmed", RightsConfirmationRequired)]).ToProblem();
        }

        await using var stream = file.OpenReadStream();
        var result = await service.UploadAsync(stream, file.FileName, file.Length, ct);
        return result.IsSuccess
            ? TypedResults.Created($"/api/v1/files/{result.Value.Id}", result.Value)
            : result.Error.ToProblem();
    }
}
