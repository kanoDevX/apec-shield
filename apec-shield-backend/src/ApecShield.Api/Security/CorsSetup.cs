namespace ApecShield.Api.Security;

/// <summary>
/// CORS (spec §10 #16). Production serves the SPA from the same origin and registers no CORS policy at
/// all, so no <c>Access-Control-Allow-*</c> header is ever sent. Development allows exactly the Vite dev
/// server origin(s) from <c>Cors:DevOrigins</c>, with credentials and an explicit method/header list.
/// The same rules cover the SignalR hubs (they are ordinary endpoints behind the same middleware).
/// </summary>
internal static class CorsSetup
{
    public const string DevSpaPolicy = "DevSpa";
    public const string DefaultDevOrigin = "https://localhost:5173";

    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

    private static readonly string[] Headers =
        ["Content-Type", CsrfProtection.HeaderName, "X-Requested-With", "X-SignalR-User-Agent"];

    public static IServiceCollection AddApecCors(this IServiceCollection services, IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return services;
        }

        var origins = configuration.GetSection("Cors:DevOrigins").Get<string[]>() is { Length: > 0 } configured
            ? configured
            : [DefaultDevOrigin];
        foreach (var origin in origins)
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || !string.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal)
                || origin.Contains('*', StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Cors:DevOrigins entry '{origin}' must be an exact origin such as {DefaultDevOrigin}.");
            }
        }

        return services.AddCors(options => options.AddPolicy(DevSpaPolicy, policy => policy
            .WithOrigins(origins)
            .WithMethods(Methods)
            .WithHeaders(Headers)
            .WithExposedHeaders(Endpoints.Ai.AiQuotaFilter.RemainingHeader)
            .AllowCredentials()));
    }

    public static IApplicationBuilder UseApecCors(this IApplicationBuilder app, IWebHostEnvironment environment) =>
        environment.IsDevelopment() ? app.UseCors(DevSpaPolicy) : app;
}
