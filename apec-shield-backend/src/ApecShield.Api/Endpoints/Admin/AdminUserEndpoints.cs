using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Admin.Users;

namespace ApecShield.Api.Endpoints.Admin;

internal static class AdminUserEndpoints
{
    public static void MapAdminUserEndpoints(this RouteGroupBuilder admin)
    {
        var users = admin.MapGroup("/users");

        users.MapGet("/", async ([AsParameters] UserListQuery query, IAdminUserService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(query, ct)));

        users.MapGet("/suggest-username", async (string fullName, IAdminUserService service, CancellationToken ct) =>
            TypedResults.Ok(await service.SuggestUserNameAsync(fullName, ct)));

        users.MapGet("/{id:guid}", async (Guid id, IAdminUserService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp());

        users.MapPost("/", async (CreateUserRequest request, HttpContext http, IAdminUserService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(request, ct);
                http.Response.Headers.CacheControl = "no-store"; // contains the one-time temporary password
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/admin/users/{result.Value.User.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<CreateUserRequest>();

        users.MapPatch("/{id:guid}", async (Guid id, UpdateUserRequest request, IAdminUserService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<UpdateUserRequest>();

        users.MapPost("/{id:guid}/deactivate", async (Guid id, IAdminUserService service, CancellationToken ct) =>
            (await service.SetActiveAsync(id, isActive: false, ct)).ToHttp());

        users.MapPost("/{id:guid}/reactivate", async (Guid id, IAdminUserService service, CancellationToken ct) =>
            (await service.SetActiveAsync(id, isActive: true, ct)).ToHttp());

        users.MapPost("/{id:guid}/reset-password", async (Guid id, HttpContext http, IAdminUserService service, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store"; // the temporary password is returned once
            return (await service.ResetPasswordAsync(id, ct)).ToHttp();
        });

        users.MapPost("/{id:guid}/unlock", async (Guid id, IAdminUserService service, CancellationToken ct) =>
            (await service.UnlockAsync(id, ct)).ToHttp());

        users.MapPost("/{id:guid}/reset-mfa", async (Guid id, ReasonRequest request, IAdminUserService service, CancellationToken ct) =>
                (await service.ResetMfaAsync(id, request, ct)).ToHttp())
            .Validate<ReasonRequest>();
    }
}
