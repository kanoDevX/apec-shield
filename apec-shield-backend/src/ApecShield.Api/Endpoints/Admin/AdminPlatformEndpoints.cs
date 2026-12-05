using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>
/// <c>/admin/settings</c>, <c>/admin/features</c> (F17, audited with old and new values), <c>/admin/legal</c> and
/// <c>/admin/data-requests</c> (F19).
/// </summary>
internal static class AdminPlatformEndpoints
{
    public static void MapAdminPlatformEndpoints(this RouteGroupBuilder admin)
    {
        var settings = admin.MapGroup("/settings").WithTags("Admin settings");
        settings.MapGet("/", async (ISettingsService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        settings.MapPut("/{key}", async (string key, UpdateSettingRequest request, ISettingsService service, CancellationToken ct) =>
            (await service.SetAsync(key, request, ct)).ToHttp());

        var features = admin.MapGroup("/features").WithTags("Admin settings");
        features.MapGet("/", async (IFeatureFlagService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        features.MapPut("/{name}", async (string name, UpdateFeatureFlagRequest request, IFeatureFlagService service, CancellationToken ct) =>
            (await service.SetAsync(name, request, ct)).ToHttp());

        var legal = admin.MapGroup("/legal/privacy").WithTags("Admin compliance");
        legal.MapGet("/", async (ILegalDocumentService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(LegalDocumentKind.Privacy, ct)));
        legal.MapPut("/{version:int}/{language}", async (int version, string language, SaveLegalDocumentRequest request,
                ILegalDocumentService service, CancellationToken ct) =>
                (await service.SaveAsync(LegalDocumentKind.Privacy, version, language, request, ct)).ToHttp())
            .Validate<SaveLegalDocumentRequest>();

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
