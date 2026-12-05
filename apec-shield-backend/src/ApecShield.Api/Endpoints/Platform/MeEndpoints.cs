using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Notifications;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Api.Endpoints.Platform;

/// <summary>
/// Every signed-in user (any role, full session): notification centre and preferences (F16), privacy consent and own
/// data requests (F19), and the list of enabled features (F17).
/// </summary>
internal static class MeEndpoints
{
    public static RouteGroupBuilder MapMeEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/features", async (IFeatureFlagService features, CancellationToken ct) =>
            TypedResults.Ok(new { enabled = await features.EnabledAsync(ct) })).RequireAuthorization(AuthPolicies.FullSession).WithTags("Platform");

        var me = v1.MapGroup("/me").RequireAuthorization(AuthPolicies.FullSession).WithTags("Me");

        me.MapGet("/notifications", async (int? page, int? pageSize, bool? unreadOnly, HttpContext http, INotificationService service,
                CancellationToken ct) => TypedResults.Ok(await service.ListAsync(http.User.RequiredUserId(),
                new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), unreadOnly ?? false, ct)));
        me.MapPost("/notifications/{id:guid}/read", async (Guid id, HttpContext http, INotificationService service, CancellationToken ct) =>
            (await service.MarkReadAsync(http.User.RequiredUserId(), id, ct)).ToHttp());
        me.MapPost("/notifications/read-all", async (HttpContext http, INotificationService service, CancellationToken ct) =>
            TypedResults.Ok(new { marked = await service.MarkAllReadAsync(http.User.RequiredUserId(), ct) }));
        me.MapGet("/notification-preferences", async (HttpContext http, INotificationService service, CancellationToken ct) =>
            TypedResults.Ok(await service.PreferencesAsync(http.User.RequiredUserId(), ct)));
        me.MapPut("/notification-preferences", async (UpdateNotificationPreferencesRequest request, HttpContext http,
                INotificationService service, CancellationToken ct) =>
                TypedResults.Ok(await service.SetPreferencesAsync(http.User.RequiredUserId(), request, ct)))
            .Validate<UpdateNotificationPreferencesRequest>();

        me.MapGet("/consent", async (HttpContext http, IConsentService consent, CancellationToken ct) =>
            TypedResults.Ok(await consent.StatusAsync(http.User.RequiredUserId(), ct)));
        me.MapPost("/consent", async (AcceptConsentRequest request, HttpContext http, ClientContextFactory clients, IConsentService consent,
                CancellationToken ct) => (await consent.AcceptAsync(http.User.RequiredUserId(), request, clients.Create(http).IpHash, ct)).ToHttp())
            .Validate<AcceptConsentRequest>();

        me.MapGet("/data-requests", async (HttpContext http, IDataRequestService requests, CancellationToken ct) =>
            TypedResults.Ok(await requests.MineAsync(http.User.RequiredUserId(), ct)));
        me.MapPost("/data-requests", async (CreateDataRequestRequest request, HttpContext http, IDataRequestService requests,
                CancellationToken ct) => (await requests.CreateAsync(http.User.RequiredUserId(), request, ct)).ToHttp())
            .Validate<CreateDataRequestRequest>();

        // One-time export download: the Admin or the person the data is about; the token is the single-use link.
        v1.MapGet("/data-exports/{token}", async (string token, IDataRequestService requests, CancellationToken ct) =>
            {
                var file = await requests.DownloadAsync(token, ct);
                return file.IsSuccess
                    ? TypedResults.File(file.Value.Content, "application/zip", file.Value.FileName)
                    : file.Error.ToProblem();
            })
            .RequireAuthorization(AuthPolicies.FullSession).RequireRateLimiting(RateLimiting.Export).WithTags("Me");
        return me;
    }
}
