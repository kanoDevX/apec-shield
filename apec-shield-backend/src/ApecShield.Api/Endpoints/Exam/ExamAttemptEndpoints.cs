using System.Text.Json;
using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;

namespace ApecShield.Api.Endpoints.Exam;

/// <summary>
/// Exam endpoints <c>/api/v1/me/attempts/{id}</c>. Each requires the Student who owns the attempt
/// (404 otherwise) and the matching <c>as_exam</c> cookie; every response carries <c>X-Server-Time</c>.
/// </summary>
internal static class ExamAttemptEndpoints
{
    private const int MaxBeaconBytes = 2048;

    private static readonly JsonSerializerOptions BeaconJson = new(JsonSerializerDefaults.Web);

    public static void MapExamAttemptEndpoints(this RouteGroupBuilder me)
    {
        var attempt = me.MapGroup("/attempts/{id:guid}").AddEndpointFilter<ServerTimeFilter>().WithTags("Exam");

        attempt.MapGet("/state", async (Guid id, HttpContext http, ExamCallerFactory callers, IExamService exam, CancellationToken ct) =>
            (await exam.GetStateAsync(id, callers.Create(http, id), ct)).ToHttp());

        attempt.MapGet("/questions/{position:int}", async (Guid id, int position, HttpContext http, ExamCallerFactory callers,
                IExamService exam, CancellationToken ct) =>
            (await exam.GetQuestionAsync(id, position, callers.Create(http, id), ct)).ToHttp());

        attempt.MapPut("/questions/{position:int}/answer", async (Guid id, int position, SaveAnswerRequest request,
                HttpContext http, ExamCallerFactory callers, IExamService exam, CancellationToken ct) =>
                (await exam.SaveAnswerAsync(id, position, request, callers.Create(http, id), ct)).ToHttp())
            .RequireRateLimiting(RateLimiting.ExamAnswer);

        attempt.MapPost("/submit", SubmitAsync);

        attempt.MapPost("/violations", async (Guid id, ReportViolationRequest request, HttpContext http, ExamCallerFactory callers,
                IExamService exam, CancellationToken ct) =>
                (await exam.ReportViolationAsync(id, request, callers.Create(http, id), ct)).ToHttp())
            .Validate<ReportViolationRequest>()
            .RequireRateLimiting(RateLimiting.ExamViolation);

        attempt.MapPost("/beacon", BeaconAsync)
            .WithMetadata(new SkipAntiforgeryAttribute())
            .Accepts<string>("text/plain");
    }

    private static async Task<IResult> SubmitAsync(Guid id, HttpContext http, ExamCallerFactory callers, IExamService exam,
        CancellationToken ct)
    {
        var result = await exam.SubmitAsync(id, callers.Create(http, id), ct);
        if (!result.IsSuccess)
        {
            return result.Error.ToProblem();
        }

        ExamCookie.Clear(http.Response);
        return TypedResults.Ok(result.Value);
    }

    /// <summary>
    /// Page-unload beacon. Exempt from the CSRF header check because <c>sendBeacon</c> cannot send
    /// headers; instead it needs a same-origin fetch, the exam cookie and the attempt id in the body.
    /// </summary>
    private static async Task<IResult> BeaconAsync(Guid id, HttpContext http, ExamCallerFactory callers, IExamService exam,
        CancellationToken ct)
    {
        if (!IsSameOrigin(http.Request))
        {
            return ExamErrors.BeaconRejected.ToProblem();
        }

        var body = await ReadBeaconAsync(http.Request, ct);
        if (body is null || body.AttemptId != id)
        {
            return ExamErrors.BeaconRejected.ToProblem();
        }

        var report = new ReportViolationRequest(nameof(ViolationType.PageUnload), body.ClientTimestamp, DurationMs: null, Details: null);
        var result = await exam.ReportViolationAsync(id, report, callers.Create(http, id), ct);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
    }

    private static bool IsSameOrigin(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        if (fetchSite.Length > 0)
        {
            return string.Equals(fetchSite, "same-origin", StringComparison.Ordinal);
        }

        var origin = request.Headers.Origin.ToString();
        return origin.Length > 0
            && string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<BeaconBody?> ReadBeaconAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength > MaxBeaconBytes)
        {
            return null;
        }

        var buffer = new byte[MaxBeaconBytes + 1];
        var total = 0;
        int read;
        while (total < buffer.Length && (read = await request.Body.ReadAsync(buffer.AsMemory(total), ct)) > 0)
        {
            total += read;
        }

        if (total is 0 or > MaxBeaconBytes)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<BeaconBody>(buffer.AsSpan(0, total), BeaconJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
