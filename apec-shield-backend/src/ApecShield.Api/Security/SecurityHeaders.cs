namespace ApecShield.Api.Security;

/// <summary>The header values; separate from the middleware so tests and docs refer to one definition.</summary>
internal static class SecurityHeaders
{
    public const string PermissionsPolicy = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
    public const string NoStore = "no-store";

    /// <summary>Interactive API reference (Development only) needs its own inline scripts and is exempt from the CSP.</summary>
    private static readonly PathString[] DevelopmentDocs = ["/scalar", "/openapi"];

    private static readonly string[] RemovedHeaders = ["Server", "X-Powered-By", "X-AspNet-Version", "SourceMap", "X-SourceMap"];

    public static void ConfigureHsts(Microsoft.AspNetCore.HttpsPolicy.HstsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.MaxAge = TimeSpan.FromDays(365);
        options.IncludeSubDomains = true;
        options.Preload = false;
    }

    /// <summary>
    /// <c>connect-src</c> allows the page's own origin and the SignalR WebSocket on the same host
    /// (<c>Host</c> is validated by host filtering against <c>AllowedHosts</c>).
    /// </summary>
    public static string ContentSecurityPolicy(HostString host) =>
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' blob: data:; font-src 'self'; "
        + $"connect-src 'self'{(host.HasValue ? $" wss://{host.Value}" : string.Empty)}; frame-ancestors 'none'; base-uri 'self'; "
        + "form-action 'self'; object-src 'none'; upgrade-insecure-requests";

    public static void Apply(HttpContext http, bool development)
    {
        ArgumentNullException.ThrowIfNull(http);
        var headers = http.Response.Headers;

        if (!(development && DevelopmentDocs.Any(p => http.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase))))
        {
            headers.ContentSecurityPolicy = ContentSecurityPolicy(http.Request.Host);
        }

        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = PermissionsPolicy;
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        // API data (authenticated JSON, exports) is never stored by browsers or proxies unless an endpoint
        // opted into a private cache itself (question images).
        if (http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(headers.CacheControl))
        {
            headers.CacheControl = NoStore;
            headers.Pragma = "no-cache";
        }

        foreach (var name in RemovedHeaders)
        {
            headers.Remove(name);
        }
    }
}
