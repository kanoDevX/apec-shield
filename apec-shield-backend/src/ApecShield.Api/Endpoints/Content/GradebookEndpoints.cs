using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Features.Academic;
using ApecShield.Application.Features.Collaborators;
using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>
/// Gradebook (F11), co-teachers (F15) and the academic calendar for teachers (F14). Module permissions are declared
/// per endpoint and checked by <see cref="ModuleAccessFilter"/>.
/// </summary>
internal static class GradebookEndpoints
{
    public static void MapGradebookEndpoints(this RouteGroupBuilder teacher)
    {
        teacher.MapGet("/semesters", async (IAcademicService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListSemestersAsync(ct))).WithTags("Academic");
        teacher.MapGet("/grading-scales", async (IGradingScaleService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct))).WithTags("Academic");

        MapCollaborators(teacher);

        var gradebook = teacher.MapGroup("/modules/{id:guid}/gradebook").WithTags("Gradebook")
            .RequireModule(ModuleResource.Module, "id", ModulePermission.ViewResults, ModulePermission.Grade);

        gradebook.MapGet("/", async (Guid id, IGradebookService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp());

        gradebook.MapPut("/items", async (Guid id, SaveGradebookItemsRequest request, IGradebookService service, CancellationToken ct) =>
                (await service.SaveItemsAsync(id, request, ct)).ToHttp())
            .Validate<SaveGradebookItemsRequest>();

        gradebook.MapPut("/{studentId:guid}", async (Guid id, Guid studentId, AdjustGradeRequest request, IGradebookService service,
                CancellationToken ct) => (await service.AdjustAsync(id, studentId, request, ct)).ToHttp())
            .Validate<AdjustGradeRequest>();

        gradebook.MapPost("/items/{testId:guid}/publish", async (Guid id, Guid testId, IGradebookService service, CancellationToken ct) =>
            (await service.PublishAsync(id, testId, true, ct)).ToHttp());

        gradebook.MapPost("/items/{testId:guid}/unpublish", async (Guid id, Guid testId, IGradebookService service, CancellationToken ct) =>
            (await service.PublishAsync(id, testId, false, ct)).ToHttp());

        gradebook.MapGet("/export", async (Guid id, string? lang, ICurrentUser user, IGradebookService service, CancellationToken ct) =>
            {
                if (!DocumentLanguage.TryResolve(lang, user.Language, out var language, out var error))
                {
                    return error!.ToProblem();
                }

                var result = await service.ExportAsync(id, language, ct);
                return result.IsSuccess
                    ? TypedResults.File(result.Value.Content, result.Value.ContentType, result.Value.DownloadName)
                    : result.Error.ToProblem();
            })
            .RequireRateLimiting(RateLimiting.Export);
    }

    private static void MapCollaborators(RouteGroupBuilder teacher)
    {
        var collaborators = teacher.MapGroup("/modules/{id:guid}/collaborators").WithTags("Collaborators")
            .RequireModule(ModuleResource.Module, "id", ModulePermission.View, ModulePermission.ManageCollaborators);

        collaborators.MapGet("/", async (Guid id, IModuleCollaboratorService service, CancellationToken ct) =>
            (await service.ListAsync(id, ct)).ToHttp());

        collaborators.MapPost("/", async (Guid id, SaveCollaboratorRequest request, IModuleCollaboratorService service,
                CancellationToken ct) => (await service.AddAsync(id, request, ct)).ToHttp())
            .Validate<SaveCollaboratorRequest>();

        collaborators.MapPut("/{teacherId:guid}", async (Guid id, Guid teacherId, ChangeCollaboratorRoleRequest request,
                IModuleCollaboratorService service, CancellationToken ct) =>
                (await service.ChangeRoleAsync(id, teacherId, request, ct)).ToHttp())
            .Validate<ChangeCollaboratorRoleRequest>();

        collaborators.MapDelete("/{teacherId:guid}", async (Guid id, Guid teacherId, IModuleCollaboratorService service,
            CancellationToken ct) => (await service.RemoveAsync(id, teacherId, ct)).ToHttp());
    }
}
