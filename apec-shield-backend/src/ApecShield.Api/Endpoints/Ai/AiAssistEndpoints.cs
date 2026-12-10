using System.Globalization;
using System.Text.Json;
using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;

namespace ApecShield.Api.Endpoints.Ai;

/// <summary>
/// AI assist features (generation, translation, quality review, essay assist and calculated variants), each behind its feature flag (<c>403 FEATURE_DISABLED</c>), the
/// <c>ai</c> rate limit and the daily quota (units: 1 per 10 questions, 1 per 5 essays; <c>X-AI-Quota-Remaining</c>).
/// They only queue jobs (<c>202 {jobId, quotaUnits}</c>); results are suggestions a teacher reviews.
/// </summary>
internal static class AiAssistEndpoints
{
    private const long MaxUploadRequestBytes = 11 * 1024 * 1024;
    private const string ValidationFailed = "VALIDATION_FAILED";

    private static readonly JsonSerializerOptions MixJson = new(JsonSerializerDefaults.Web);

    public static void MapAiAssistEndpoints(this RouteGroupBuilder ai)
    {
        ai.MapPost("/generate-questions", GenerateAsync)
            .RequireFeature(FeatureNames.AiQuestionGeneration)
            .RequireRateLimiting(RateLimiting.Ai)
            .AddEndpointFilter<AiQuotaFilter>()
            .DisableAntiforgery(); // the form-binding check; the API's own CSRF filter still applies

        ai.MapPost("/translate", async (AiTranslateRequest request, IAiAssistService service, CancellationToken ct) =>
                Accepted(await service.TranslateAsync(request, ct)))
            .RequireFeature(FeatureNames.AiTranslation)
            .Validate<AiTranslateRequest>().RequireRateLimiting(RateLimiting.Ai).AddEndpointFilter<AiQuotaFilter>();

        ai.MapPost("/quality-review", async (AiQualityReviewRequest request, IAiAssistService service, CancellationToken ct) =>
                Accepted(await service.ReviewQualityAsync(request, ct)))
            .RequireFeature(FeatureNames.AiQualityReview)
            .Validate<AiQualityReviewRequest>().RequireRateLimiting(RateLimiting.Ai).AddEndpointFilter<AiQuotaFilter>();

        ai.MapPost("/essay-assist", async (AiEssayAssistRequest request, IAiAssistService service, CancellationToken ct) =>
                Accepted(await service.AssistEssaysAsync(request, ct)))
            .RequireFeature(FeatureNames.AiEssayAssist)
            .Validate<AiEssayAssistRequest>().RequireRateLimiting(RateLimiting.Ai).AddEndpointFilter<AiQuotaFilter>();

        ai.MapPost("/calculated-variants", async (AiCalculatedVariantsRequest request, IAiAssistService service, CancellationToken ct) =>
                Accepted(await service.ProposeCalculatedAsync(request, ct)))
            .RequireFeature(FeatureNames.AiQuestionGeneration)
            .Validate<AiCalculatedVariantsRequest>().RequireRateLimiting(RateLimiting.Ai).AddEndpointFilter<AiQuotaFilter>();

        ai.MapPost("/jobs/{id:guid}/translated-test", async (Guid id, CreateTranslatedTestRequest request,
                ITranslatedTestService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(id, request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/tests/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .RequireFeature(FeatureNames.AiTranslation)
            .Validate<CreateTranslatedTestRequest>();
    }

    /// <summary>Stored results: quality reports (ViewResults) and essay suggestions (Grade).</summary>
    public static void MapAiAssistResultEndpoints(this RouteGroupBuilder teacher)
    {
        teacher.MapGet("/tests/{id:guid}/quality-reports", async (Guid id, IQualityReportService service, CancellationToken ct) =>
                (await service.ListAsync(id, ct)).ToHttp())
            .WithTags("AI").RequireModule(ModuleResource.Test, "id", ModulePermission.ViewResults, ModulePermission.ViewResults);

        teacher.MapGet("/quality-reports/{id:guid}", async (Guid id, IQualityReportService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp()).WithTags("AI");

        teacher.MapGet("/tests/{id:guid}/essay-suggestions", async (Guid id, Guid? questionId, IEssaySuggestionService service,
                CancellationToken ct) => (await service.ListAsync(id, questionId, ct)).ToHttp())
            .WithTags("AI").RequireModule(ModuleResource.Test, "id", ModulePermission.Grade, ModulePermission.Grade);

        teacher.MapPost("/essay-suggestions/{id:guid}/accept", async (Guid id, AcceptEssaySuggestionRequest request,
                IEssaySuggestionService service, CancellationToken ct) => (await service.AcceptAsync(id, request, ct)).ToHttp())
            .Validate<AcceptEssaySuggestionRequest>()
            .WithTags("AI");
    }

    private static async Task<IResult> GenerateAsync(HttpContext http, IAiAssistService service, CancellationToken ct)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = MaxUploadRequestBytes;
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

        var request = ParseGenerate(form, fields);
        if (fields.Count > 0 || file is null)
        {
            return Error.Validation(ValidationFailed, fields).ToProblem();
        }

        await using var stream = file.OpenReadStream();
        return Accepted(await service.GenerateAsync(request, new AiUpload(stream, file.FileName, file.Length), ct));
    }

    private static AiGenerateRequest ParseGenerate(IFormCollection form, List<FieldError> fields)
    {
        var testId = OptionalGuid(form, "testId", fields);
        var categoryId = OptionalGuid(form, "bankCategoryId", fields);
        var count = 0;
        if (!int.TryParse(form["count"], NumberStyles.None, CultureInfo.InvariantCulture, out count))
        {
            fields.Add(new FieldError("count", "REQUIRED"));
        }

        var types = new List<QuestionType>();
        foreach (var value in Values(form["types"]))
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) || !Enum.TryParse<QuestionType>(value, ignoreCase: true, out var type))
            {
                fields.Add(new FieldError("types", "INVALID"));
                break;
            }

            types.Add(type);
        }

        var mix = DifficultyMix.Default;
        if (!string.IsNullOrEmpty(form["difficultyMix"]))
        {
            try
            {
                mix = JsonSerializer.Deserialize<DifficultyMix>(form["difficultyMix"].ToString(), MixJson) ?? mix;
            }
            catch (JsonException)
            {
                fields.Add(new FieldError("difficultyMix", "INVALID"));
            }
        }

        var language = string.IsNullOrEmpty(form["language"]) ? null : form["language"].ToString();
        var topic = string.IsNullOrEmpty(form["topicHint"]) ? null : form["topicHint"].ToString();
        return new AiGenerateRequest(testId, categoryId, count, types, mix, language, topic);
    }

    private static Guid? OptionalGuid(IFormCollection form, string name, List<FieldError> fields)
    {
        if (string.IsNullOrEmpty(form[name]))
        {
            return null;
        }

        if (Guid.TryParse(form[name], out var id) && id != Guid.Empty)
        {
            return id;
        }

        fields.Add(new FieldError(name, "INVALID"));
        return null;
    }

    /// <summary>Repeated fields (<c>types=a&amp;types=b</c>) and comma-separated values alike.</summary>
    private static IEnumerable<string> Values(StringValues values) =>
        values.SelectMany(v => (v ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static IResult Accepted(Result<AiQuotedJobDto> result) =>
        result.IsSuccess
            ? TypedResults.Accepted($"/api/v1/ai/jobs/{result.Value.JobId}", result.Value)
            : result.Error.ToProblem();
}
