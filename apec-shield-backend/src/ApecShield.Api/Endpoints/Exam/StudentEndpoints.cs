using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Features.Appeals;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Gradebook;
using ApecShield.Application.Features.Sessions;
using ApecShield.Application.Features.Settings;
using ApecShield.Application.Features.StudentResults;

namespace ApecShield.Api.Endpoints.Exam;

/// <summary>Student area <c>/api/v1/me</c>: assigned modules and tests, start / resume of attempts.</summary>
internal static class StudentEndpoints
{
    public static RouteGroupBuilder MapStudentEndpoints(this RouteGroupBuilder v1)
    {
        var me = v1.MapGroup("/me").RequireAuthorization(AuthPolicies.StudentOnly).WithTags("Student");

        me.MapGet("/modules", async (HttpContext http, IStudentTestCatalog catalog, CancellationToken ct) =>
            TypedResults.Ok(await catalog.ListModulesAsync(http.User.RequiredUserId(), ct)));

        me.MapGet("/tests", async (Guid? moduleId, HttpContext http, IStudentTestCatalog catalog, CancellationToken ct) =>
            TypedResults.Ok(await catalog.ListTestsAsync(http.User.RequiredUserId(), moduleId, ct)));

        me.MapGet("/tests/{id:guid}", async (Guid id, HttpContext http, IStudentTestCatalog catalog, CancellationToken ct) =>
            (await catalog.GetTestAsync(http.User.RequiredUserId(), id, ct)).ToHttp());

        me.MapGet("/tests/{id:guid}/eligibility", async (Guid id, HttpContext http, ExamCallerFactory callers, IExamService exam,
            CancellationToken ct) => (await exam.EligibilityAsync(id, callers.Create(http, token: null), ct)).ToHttp());

        // Classroom sessions (F07): join by the room PIN (rate-limited per student in the service), then wait in the lobby.
        me.MapPost("/sessions/join", async (JoinSessionRequest request, HttpContext http, IStudentSessionService sessions,
                CancellationToken ct) => (await sessions.JoinAsync(http.User.RequiredUserId(), request, ct)).ToHttp())
            .RequireFeature(FeatureNames.ExamSessions).Validate<JoinSessionRequest>();
        me.MapGet("/sessions/{sessionId:guid}", async (Guid sessionId, HttpContext http, IStudentSessionService sessions,
            CancellationToken ct) => (await sessions.GetAsync(http.User.RequiredUserId(), sessionId, ct)).ToHttp())
            .RequireFeature(FeatureNames.ExamSessions);

        me.MapPost("/tests/{testId:guid}/attempts", StartAsync)
            .Validate<StartAttemptRequest>()
            .AddEndpointFilter<ServerTimeFilter>();

        me.MapGet("/attempts/{id:guid}/result", async (Guid id, HttpContext http, IStudentResultService results, CancellationToken ct) =>
            (await results.GetAsync(http.User.RequiredUserId(), id, ct)).ToHttp());

        // Appeals (F13) and the published gradebook (F11).
        me.MapPost("/attempts/{id:guid}/appeals", async (Guid id, CreateAppealRequest request, HttpContext http, IAppealService appeals,
                CancellationToken ct) => (await appeals.CreateAsync(http.User.RequiredUserId(), id, request, ct)).ToHttp())
            .Validate<CreateAppealRequest>();
        me.MapGet("/attempts/{id:guid}/appeals", async (Guid id, HttpContext http, IAppealService appeals, CancellationToken ct) =>
            (await appeals.MineAsync(http.User.RequiredUserId(), id, ct)).ToHttp());
        me.MapGet("/gradebook", async (HttpContext http, IGradebookService gradebook, CancellationToken ct) =>
            TypedResults.Ok(await gradebook.MineAsync(http.User.RequiredUserId(), ct)));

        me.MapExamAttemptEndpoints();
        return me;
    }

    private static async Task<IResult> StartAsync(Guid testId, StartAttemptRequest request, HttpContext http,
        ExamCallerFactory callers, IExamService exam, CancellationToken ct)
    {
        var result = await exam.StartAsync(testId, request, callers.Create(http, token: null), ct);
        if (!result.IsSuccess)
        {
            return result.Error.ToProblem();
        }

        ExamCookie.Write(http.Response, result.Value.Ticket);
        return TypedResults.Ok(result.Value.Session);
    }
}
