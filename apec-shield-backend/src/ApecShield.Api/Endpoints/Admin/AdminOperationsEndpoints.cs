using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Admin.Audit;
using ApecShield.Application.Features.Admin.Modules;
using ApecShield.Application.Features.Admin.Overview;
using ApecShield.Api.Security;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary>Audit log (read-only), module ownership transfer and the platform overview.</summary>
internal static class AdminOperationsEndpoints
{
    public static void MapAdminOperationsEndpoints(this RouteGroupBuilder admin)
    {
        admin.MapGet("/audit-log", async ([AsParameters] AuditLogQuery query, IAuditLogQueryService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(query, ct)));

        admin.MapGet("/audit-log/export", async ([AsParameters] AuditLogQuery query, HttpContext http,
                IAuditLogQueryService service, CancellationToken ct) =>
            {
                var file = await service.ExportCsvAsync(query, ct);
                http.Response.Headers.CacheControl = "no-store";
                return TypedResults.Stream(file.Content, file.ContentType, file.DownloadName);
            })
            .RequireRateLimiting(RateLimiting.Export);
        admin.MapGet("/modules", async ([AsParameters] AdminModuleListQuery query, IModuleTransferService service,
            CancellationToken ct) => TypedResults.Ok(await service.ListAsync(query, ct)));
        admin.MapPost("/modules/{id:guid}/transfer", async (Guid id, TransferModuleRequest request,
                IModuleTransferService service, CancellationToken ct) => (await service.TransferAsync(id, request, ct)).ToHttp())
            .Validate<TransferModuleRequest>();

        admin.MapGet("/overview", async (IAdminOverviewService service, CancellationToken ct) =>
            TypedResults.Ok(await service.GetAsync(ct)));
    }
}
