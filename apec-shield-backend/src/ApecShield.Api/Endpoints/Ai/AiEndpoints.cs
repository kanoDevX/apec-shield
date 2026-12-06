using System.Globalization;
using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Modules;
using Microsoft.AspNetCore.Http.Features;

namespace ApecShield.Api.Endpoints.Ai;

/// <summary>
/// Teacher AI features (teacher group: Teacher role with MFA). Requests are rate limited (<c>ai</c>, 10/min) and count
/// towards the daily quota; they only queue jobs (<c>202 {jobId}</c>) — the AI service is called in the background.
/// </summary>
internal static class AiEndpoints
{
    /// <summary>Envelope limit for a 10 MB file plus multipart overhead; the service enforces the exact limit.</summary>
    private const long MaxImportRequestBytes = 11 * 1024 * 1024;
    private const string ValidationFailed = "VALIDATION_FAILED";

    public static void MapAiEndpoints(this RouteGroupBuilder teacher)
    {
        var ai = teacher.MapGroup("/ai").WithTags("AI").AddEndpointFilter<AiSwitchFilter>();

        ai.MapPost("/import", ImportAsync)
            .RequireFeature(FeatureNames.AiQuestionGeneration)
            .RequireRateLimiting(RateLimiting.Ai)
            .AddEndpointFilter<AiQuotaFilter>()
            .DisableAntiforgery(); // the form-binding check; the API's own CSRF filter still applies

        ai.MapGet("/jobs/{id:guid}", async (Guid id, IAiJobService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp());

        ai.MapPost("/analysis/attempts/{id:guid}", async (Guid id, IAiJobService service, CancellationToken ct) =>
                Accepted(await service.AnalyseAttemptAsync(id, ct)))
            .RequireRateLimiting(RateLimiting.Ai)
            .AddEndpointFilter<AiQuotaFilter>().RequireModule(ModuleResource.Attempt, "id", ModulePermission.Monitor, ModulePermission.Monitor);

        ai.MapPost("/analysis/tests/{id:guid}", async (Guid id, IAiJobService service, CancellationToken ct) =>
                Accepted(await service.AnalyseCohortAsync(id, ct)))
            .RequireRateLimiting(RateLimiting.Ai)
            .AddEndpointFilter<AiQuotaFilter>().RequireModule(ModuleResource.Test, "id", ModulePermission.Monitor, ModulePermission.Monitor);

        ai.MapAiAssistEndpoints();
        teacher.MapAiAssistResultEndpoints();

        var reports = teacher.MapGroup("/integrity-reports").WithTags("AI");

        reports.MapGet("/", async (Guid? testId, IIntegrityReportService service, CancellationToken ct) =>
            testId is { } id && id != Guid.Empty
                ? (await service.ListAsync(id, ct)).ToHttp()
                : Error.Validation(ValidationFailed, [new FieldError("testId", "REQUIRED")]).ToProblem());

        reports.MapGet("/{id:guid}", async (Guid id, IIntegrityReportService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp());
    }

    private static async Task<IResult> ImportAsync(HttpContext http, IAiImportService service, CancellationToken ct)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = MaxImportRequestBytes;
        }

        if (!http.Request.HasFormContentType)
        {
            return Error.Validation("FILE_REQUIRED", [new FieldError("file", "REQUIRED")]).ToProblem();
        }

        var form = await http.Request.ReadFormAsync(ct);
        var fields = new List<FieldError>();
        var file = form.Files.GetFile("file");
        if (file is null)
        {
            fields.Add(new FieldError("file", "REQUIRED"));
        }

        if (!Guid.TryParse(form["testId"], out var testId) || testId == Guid.Empty)
        {
            fields.Add(new FieldError("testId", "REQUIRED"));
        }

        var suggest = false;
        if (!string.IsNullOrEmpty(form["suggestAnswers"]) && !bool.TryParse(form["suggestAnswers"], out suggest))
        {
            fields.Add(new FieldError("suggestAnswers", "INVALID"));
        }

        var points = 1m;
        if (!string.IsNullOrEmpty(form["defaultPoints"])
            && !decimal.TryParse(form["defaultPoints"], NumberStyles.Number, CultureInfo.InvariantCulture, out points))
        {
            fields.Add(new FieldError("defaultPoints", "INVALID"));
        }

        if (fields.Count > 0 || file is null)
        {
            return Error.Validation(ValidationFailed, fields).ToProblem();
        }

        await using var stream = file.OpenReadStream();
        return Accepted(await service.ImportAsync(new AiImportRequest(testId, suggest, points),
            new AiUpload(stream, file.FileName, file.Length), ct));
    }

    private static IResult Accepted(Result<AiJobAcceptedDto> result) =>
        result.IsSuccess
            ? TypedResults.Accepted($"/api/v1/ai/jobs/{result.Value.JobId}", result.Value)
            : result.Error.ToProblem();
}
