using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Admin.Groups;

namespace ApecShield.Api.Endpoints.Admin;

internal static class AdminGroupEndpoints
{
    public static void MapAdminGroupEndpoints(this RouteGroupBuilder admin)
    {
        var groups = admin.MapGroup("/groups");

        groups.MapGet("/", async (bool? includeArchived, IAdminGroupService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(includeArchived ?? false, ct)));

        groups.MapGet("/{id:guid}", async (Guid id, IAdminGroupService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp());

        groups.MapPost("/", async (SaveGroupRequest request, IAdminGroupService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/admin/groups/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveGroupRequest>();

        groups.MapPut("/{id:guid}", async (Guid id, SaveGroupRequest request, IAdminGroupService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<SaveGroupRequest>();

        groups.MapPost("/{id:guid}/archive", async (Guid id, IAdminGroupService service, CancellationToken ct) =>
            (await service.ArchiveAsync(id, ct)).ToHttp());

        groups.MapPost("/{id:guid}/members", async (Guid id, GroupMembersRequest request, IAdminGroupService service,
                CancellationToken ct) => (await service.AddMembersAsync(id, request, ct)).ToHttp())
            .Validate<GroupMembersRequest>();

        groups.MapPost("/{id:guid}/members/remove", async (Guid id, GroupMembersRequest request, IAdminGroupService service,
                CancellationToken ct) => (await service.RemoveMembersAsync(id, request, ct)).ToHttp())
            .Validate<GroupMembersRequest>();
    }
}
