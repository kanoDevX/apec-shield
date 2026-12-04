using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Accommodations;
using ApecShield.Application.Features.Networks;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>Admin: named networks (F08) and standing student accommodations (F09).</summary>
internal static class AdminNetworkEndpoints
{
    public static void MapAdminNetworkEndpoints(this RouteGroupBuilder admin)
    {
        var networks = admin.MapGroup("/networks");
        networks.MapGet("/", async (INetworkService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        networks.MapPost("/", async (SaveNetworkRequest request, INetworkService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/admin/networks/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveNetworkRequest>();
        networks.MapPut("/{id:guid}", async (Guid id, SaveNetworkRequest request, INetworkService service, CancellationToken ct) =>
                (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<SaveNetworkRequest>();
        networks.MapDelete("/{id:guid}", async (Guid id, INetworkService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, ct)).ToHttp());

        admin.MapGet("/accommodations", async (IAccommodationService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct)));
        admin.MapPut("/students/{studentId:guid}/accommodation", async (Guid studentId, SaveAccommodationRequest request,
                IAccommodationService service, CancellationToken ct) => (await service.SaveAsync(studentId, request, ct)).ToHttp())
            .Validate<SaveAccommodationRequest>();
        admin.MapDelete("/students/{studentId:guid}/accommodation", async (Guid studentId, IAccommodationService service,
            CancellationToken ct) => (await service.DeleteAsync(studentId, ct)).ToHttp());
    }
}
