using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>
/// <c>/admin/settings</c>, <c>/admin/features</c> (audited with old and new values), <c>/admin/legal</c> (see
/// <see cref="AdminComplianceEndpoints"/>) and
/// <c>/admin/data-requests</c>.
/// </summary>
internal static class AdminPlatformEndpoints
{
    public static void MapAdminPlatformEndpoints(this RouteGroupBuilder admin)
    {
        var settings = admin.MapGroup("/settings").WithTags("Admin settings");
        settings.MapGet("/", async (ISettingsService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        settings.MapPut("/{key}", async (string key, UpdateSettingRequest request, ISettingsService service, CancellationToken ct) =>
            (await service.SetAsync(key, request, ct)).ToHttp());
        settings.MapPost("/email/test", async (IEmailTestService service, CancellationToken ct) =>
                (await service.SendTestAsync(ct)).ToHttp())
            .RequireRateLimiting(Security.RateLimiting.Export);

        var features = admin.MapGroup("/features").WithTags("Admin settings");
        features.MapGet("/", async (IFeatureFlagService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        features.MapPut("/{name}", async (string name, UpdateFeatureFlagRequest request, IFeatureFlagService service, CancellationToken ct) =>
            (await service.SetAsync(name, request, ct)).ToHttp());

        admin.MapAdminComplianceEndpoints();

        var requests = admin.MapGroup("/data-requests").WithTags("Admin compliance");
        requests.MapGet("/", async (DataRequestStatus? status, int? page, int? pageSize, IDataRequestService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(status, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), ct)));
        requests.MapPost("/{id:guid}/process", async (Guid id, IDataRequestService service, CancellationToken ct) =>
            (await service.ProcessAsync(id, ct)).ToHttp());
        requests.MapPost("/{id:guid}/reject", async (Guid id, RejectDataRequestRequest request, IDataRequestService service,
                CancellationToken ct) => (await service.RejectAsync(id, request, ct)).ToHttp())
            .Validate<RejectDataRequestRequest>();
        admin.MapPost("/users/{id:guid}/data-requests", async (Guid id, CreateDataRequestRequest request, IDataRequestService service,
                CancellationToken ct) => (await service.CreateAsync(id, request, ct)).ToHttp())
            .Validate<CreateDataRequestRequest>().WithTags("Admin compliance");
    }
}
