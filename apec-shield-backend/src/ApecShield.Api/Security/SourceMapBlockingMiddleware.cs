using Microsoft.Net.Http.Headers;

namespace ApecShield.Api.Security;

/// <summary>
/// Refuses to serve source maps even if one slips into <c>wwwroot</c>: any <c>*.map</c>
/// request is a 404 before static files see it.
/// </summary>
internal sealed class SourceMapBlockingMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.HasValue
            && context.Request.Path.Value.EndsWith(".map", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.Headers[HeaderNames.CacheControl] = SecurityHeaders.NoStore;
            return Task.CompletedTask;
        }

        return next(context);
    }
}
