using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Features.Tests;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Content;

internal static class TestEndpoints
{
    public static void MapTestEndpoints(this RouteGroupBuilder teacher)
    {
        var byModule = teacher.MapGroup("/modules/{moduleId:guid}/tests").WithTags("Tests").RequireModule(ModuleResource.Module, "moduleId", ModulePermission.View, ModulePermission.EditContent);

        byModule.MapGet("/", async (Guid moduleId, bool? includeArchived, ITestService service, CancellationToken ct) =>
            (await service.ListAsync(moduleId, includeArchived ?? false, ct)).ToHttp());
        // Completion (submitted/assigned) and flagged attempts per test for the module page.
        byModule.MapGet("/progress", async (Guid moduleId, ITeacherOverviewService service, CancellationToken ct) =>
            (await service.ProgressAsync(moduleId, ct)).ToHttp());

        // Teacher home "Today": published tests open now or opening before `until` (the client's end of day).
        teacher.MapGet("/tests/today", async (DateTimeOffset? until, ITeacherOverviewService service, CancellationToken ct) =>
            TypedResults.Ok(await service.TodayAsync(until, ct))).WithTags("Tests");

        byModule.MapPost("/", async (Guid moduleId, SaveTestRequest request, ITestService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(moduleId, request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/tests/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveTestRequest>();

        var tests = teacher.MapGroup("/tests/{id:guid}").WithTags("Tests").TestContent();

        tests.MapGet("/", async (Guid id, ITestService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp());

        tests.MapPut("/", async (Guid id, SaveTestRequest request, ITestService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<SaveTestRequest>();

        tests.MapPost("/publish", async (Guid id, ITestService service, CancellationToken ct) =>
            (await service.PublishAsync(id, ct)).ToHttp());
        tests.MapPost("/unpublish", async (Guid id, ITestService service, CancellationToken ct) =>
            (await service.UnpublishAsync(id, ct)).ToHttp());
        tests.MapPost("/close", async (Guid id, ITestService service, CancellationToken ct) =>
            (await service.CloseAsync(id, ct)).ToHttp());
        tests.MapPost("/reopen", async (Guid id, ITestService service, CancellationToken ct) =>
            (await service.ReopenAsync(id, ct)).ToHttp());
        tests.MapPost("/archive", async (Guid id, ITestService service, CancellationToken ct) =>
            (await service.ArchiveAsync(id, ct)).ToHttp());

        tests.MapPost("/duplicate", async (Guid id, DuplicateTestRequest? request, ITestService service, CancellationToken ct) =>
        {
            var result = await service.DuplicateAsync(id, request ?? new DuplicateTestRequest(), ct);
            return result.IsSuccess
                ? TypedResults.Created($"/api/v1/tests/{result.Value.Id}", result.Value)
                : result.Error.ToProblem();
        });

        tests.MapGet("/preview", async (Guid id, ITestService service, CancellationToken ct) =>
            (await service.PreviewAsync(id, ct)).ToHttp());
    }
}
