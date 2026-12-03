namespace ApecShield.Api.Security;

/// <summary>
/// Baseline security headers on every response. The full policy (CSP with the SignalR origin,
/// Permissions-Policy, COOP/CORP) is completed in backend prompt 08.
/// </summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var headers = ((HttpContext)state).Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers.Remove("X-Powered-By");
            return Task.CompletedTask;
        }, context);

        return next(context);
    }
}
