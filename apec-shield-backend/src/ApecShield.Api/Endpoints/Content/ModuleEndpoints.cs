using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Features.Modules;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Content;

internal static class ModuleEndpoints
{
    public static void MapModuleEndpoints(this RouteGroupBuilder teacher)
    {
        var modules = teacher.MapGroup("/modules").WithTags("Modules");

        modules.MapGet("/", async ([AsParameters] ModuleListQuery query, IModuleService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(query, ct)));

        modules.MapPost("/", async (SaveModuleRequest request, IModuleService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/modules/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveModuleRequest>();

        modules.MapGet("/{id:guid}", async (Guid id, IModuleService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp()).RequireModule(ModuleResource.Module, "id", ModulePermission.View, ModulePermission.ManageModule);

        modules.MapPut("/{id:guid}", async (Guid id, SaveModuleRequest request, IModuleService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<SaveModuleRequest>().RequireModule(ModuleResource.Module, "id", ModulePermission.View, ModulePermission.ManageModule);

        modules.MapDelete("/{id:guid}", async (Guid id, IModuleService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, ct)).ToHttp()).RequireModule(ModuleResource.Module, "id", ModulePermission.View, ModulePermission.ManageModule);

        modules.MapPost("/{id:guid}/restore", async (Guid id, IModuleService service, CancellationToken ct) =>
            (await service.RestoreAsync(id, ct)).ToHttp()).RequireModule(ModuleResource.Module, "id", ModulePermission.View, ModulePermission.ManageModule);

        var students = modules.MapGroup("/{id:guid}/students").RequireModule(ModuleResource.Module, "id", ModulePermission.View, ModulePermission.ManageModule);

        students.MapGet("/", async (Guid id, [AsParameters] ModuleStudentQuery query, IModuleService service, CancellationToken ct) =>
            (await service.ListStudentsAsync(id, query, ct)).ToHttp());

        students.MapPost("/", async (Guid id, AssignStudentsRequest request, IModuleService service, CancellationToken ct) =>
                (await service.AssignStudentsAsync(id, request, ct)).ToHttp())
            .Validate<AssignStudentsRequest>();

        students.MapPost("/add-group", async (Guid id, GroupAssignmentRequest request, IModuleService service, CancellationToken ct) =>
            (await service.AddGroupAsync(id, request, ct)).ToHttp());

        students.MapPost("/sync-group", async (Guid id, GroupAssignmentRequest request, IModuleService service, CancellationToken ct) =>
            (await service.SyncGroupAsync(id, request, ct)).ToHttp());

        students.MapDelete("/{studentId:guid}", async (Guid id, Guid studentId, IModuleService service, CancellationToken ct) =>
            (await service.RemoveStudentAsync(id, studentId, ct)).ToHttp());
    }
}
