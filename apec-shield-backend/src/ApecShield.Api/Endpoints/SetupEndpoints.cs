using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Features.Setup;

namespace ApecShield.Api.Endpoints;

/// <summary>
/// <c>/api/v1/setup</c>: one-time creation of the single Admin with the bootstrap secret. Once an
/// Admin exists the endpoint answers 404 forever.
/// </summary>
internal static class SetupEndpoints
{
    public static RouteGroupBuilder MapSetupEndpoints(this RouteGroupBuilder v1)
    {
        var setup = v1.MapGroup("/setup").WithTags("Setup").AllowAnonymous();

        setup.MapGet("/status", async (ISetupService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(new SetupStatusResponse(await service.IsSetupRequiredAsync(cancellationToken))));

        setup.MapPost("/admin", async (SetupAdminRequest request, ISetupService service, CancellationToken cancellationToken) =>
                (await service.CreateAdminAsync(request, cancellationToken)).ToHttp())
            .RequireRateLimiting(RateLimiting.Setup)
            .AddEndpointFilter(async (context, next) =>
            {
                // Checked before validation so a finished setup reveals nothing about the request shape.
                var service = context.HttpContext.RequestServices.GetRequiredService<ISetupService>();
                return await service.IsSetupRequiredAsync(context.HttpContext.RequestAborted)
                    ? await next(context)
                    : ResultHttpExtensions.NotFoundProblem();
            })
            .Validate<SetupAdminRequest>();

        return v1;
    }
}
