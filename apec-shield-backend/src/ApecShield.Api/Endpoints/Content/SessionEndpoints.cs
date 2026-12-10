using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Features.Networks;
using ApecShield.Application.Features.Overrides;
using ApecShield.Application.Features.Sessions;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Tests;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>
/// Teacher side of exam sessions: classroom sessions, the networks a test may be restricted to, per-student and
/// Per-group overrides with the effective terms and the presets of the test kinds.
/// </summary>
internal static class SessionEndpoints
{
    public static void MapSessionEndpoints(this RouteGroupBuilder teacher)
    {
        teacher.MapGet("/tests/kind-presets", () => TypedResults.Ok(TestKindPreset.All)).WithTags("Tests");
        teacher.MapGet("/networks", async (INetworkService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct))).WithTags("Tests");

        MapSessions(teacher.MapGroup("/tests/{id:guid}/sessions").WithTags("Sessions").RequireFeature(FeatureNames.ExamSessions)
            .RequireModule(ModuleResource.Test, "id", ModulePermission.View, ModulePermission.Monitor));
        MapOverrides(teacher.MapGroup("/tests/{id:guid}").WithTags("Overrides").TestContent());
    }

    private static void MapSessions(RouteGroupBuilder sessions)
    {
        sessions.MapPost("/", async (Guid id, CreateExamSessionRequest request, IExamSessionService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(id, request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/tests/{id}/sessions/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<CreateExamSessionRequest>();
        sessions.MapGet("/", async (Guid id, IExamSessionService service, CancellationToken ct) =>
            (await service.ListAsync(id, ct)).ToHttp());
        sessions.MapGet("/{sessionId:guid}", async (Guid id, Guid sessionId, IExamSessionService service, CancellationToken ct) =>
            (await service.GetAsync(id, sessionId, ct)).ToHttp());
        sessions.MapGet("/{sessionId:guid}/pin", async (Guid id, Guid sessionId, IExamSessionService service, CancellationToken ct) =>
            (await service.PinAsync(id, sessionId, ct)).ToHttp()).Needs(ModulePermission.Monitor);
        sessions.MapPost("/{sessionId:guid}/start", async (Guid id, Guid sessionId, IExamSessionService service, CancellationToken ct) =>
            (await service.StartAsync(id, sessionId, ct)).ToHttp());
        // The body is optional (older clients send none), so it is read by hand: a declared body would demand a JSON content type.
        sessions.MapPost("/{sessionId:guid}/pause", async (Guid id, Guid sessionId, HttpRequest http, IExamSessionService service,
            CancellationToken ct) =>
        {
            PauseSessionRequest? request = null;
            if (http.HasJsonContentType())
            {
                try
                {
                    request = await http.ReadFromJsonAsync<PauseSessionRequest>(ct);
                }
                catch (System.Text.Json.JsonException)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Malformed JSON body.");
                }
            }

            return (await service.PauseAsync(id, sessionId, request?.Reason, ct)).ToHttp();
        }).WithDescription("Optional JSON body: { \"reason\": string (≤ 200 characters) }, shown to the students while paused.");
        sessions.MapPost("/{sessionId:guid}/resume", async (Guid id, Guid sessionId, IExamSessionService service, CancellationToken ct) =>
            (await service.ResumeAsync(id, sessionId, ct)).ToHttp());
        sessions.MapPost("/{sessionId:guid}/close", async (Guid id, Guid sessionId, IExamSessionService service, CancellationToken ct) =>
            (await service.CloseAsync(id, sessionId, ct)).ToHttp());
        sessions.MapDelete("/{sessionId:guid}/participants/{studentId:guid}",
            async (Guid id, Guid sessionId, Guid studentId, IExamSessionService service, CancellationToken ct) =>
                (await service.KickAsync(id, sessionId, studentId, ct)).ToHttp());
    }

    private static void MapOverrides(RouteGroupBuilder tests)
    {
        tests.MapGet("/overrides", async (Guid id, ITestOverrideService service, CancellationToken ct) =>
            (await service.ListAsync(id, ct)).ToHttp());
        tests.MapPost("/overrides", async (Guid id, SaveTestOverrideRequest request, ITestOverrideService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(id, request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/tests/{id}/overrides/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveTestOverrideRequest>();
        tests.MapPut("/overrides/{overrideId:guid}", async (Guid id, Guid overrideId, SaveTestOverrideRequest request,
                ITestOverrideService service, CancellationToken ct) => (await service.UpdateAsync(id, overrideId, request, ct)).ToHttp())
            .Validate<SaveTestOverrideRequest>();
        tests.MapDelete("/overrides/{overrideId:guid}", async (Guid id, Guid overrideId, ITestOverrideService service,
            CancellationToken ct) => (await service.DeleteAsync(id, overrideId, ct)).ToHttp());
        tests.MapGet("/terms", async (Guid id, ITestOverrideService service, CancellationToken ct) =>
            (await service.TermsAsync(id, ct)).ToHttp());
    }
}
