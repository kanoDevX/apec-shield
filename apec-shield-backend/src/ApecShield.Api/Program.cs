using System.Text.Json.Serialization;
using ApecShield.Api.Endpoints;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Health;
using ApecShield.Api.Hubs;
using ApecShield.Api.Logging;
using ApecShield.Api.Observability;
using ApecShield.Api.Security;
using ApecShield.Application;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Infrastructure;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;

// Container HEALTHCHECK mode: probe /health/live and exit, without building the host.
if (HealthProbe.IsRequested(args))
{
    return await HealthProbe.RunAsync();
}

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------------------------
// Services
// ---------------------------------------------------------------------------------------------
builder.AddApecLogging();
builder.AddApecTelemetry();
ProductionGuards.EnsureSafeHostSettings(builder.Configuration, builder.Environment);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;          // do not advertise the server stack
    kestrel.Limits.MaxRequestBodySize = 1_048_576; // 1 MB default; upload endpoints raise it explicitly
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    // Polymorphic payloads (answer keys, answers) may put the "type" discriminator anywhere.
    options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;
});

builder.Services.AddApecProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddApecAuthentication();
builder.Services.AddApecAntiforgery();
builder.Services.AddApecDataProtection(builder.Configuration, builder.Environment);
builder.Services.AddApecCors(builder.Configuration, builder.Environment);
builder.Services.AddHsts(SecurityHeaders.ConfigureHsts);
builder.Services.AddApecRateLimiting(builder.Configuration);
builder.Services.AddSingleton<ClientContextFactory>();
builder.Services.AddApecRealtime();

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("sqlserver", tags: [HealthEndpoints.ReadyTag]);
builder.Services.AddOpenApi();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    // Only proxies listed in configuration (ForwardedHeaders:KnownProxies) are trusted.
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    }
});

var app = builder.Build();

// ---------------------------------------------------------------------------------------------
// HTTP pipeline — order matters:
// forwarded headers → exception handler → HSTS → HTTPS → security headers → source-map block →
// static files → routing → CORS (Development only) → authentication → rate limiter (partitions by user) → authorization →
// Consent gate → endpoints
// (CSRF is an endpoint filter on /api/v1) → SPA fallback
// ---------------------------------------------------------------------------------------------
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Service-to-service calls (the HMAC-signed AI callback) are never redirected: a 307 would drop the result. Browsers
// still get HTTPS; in production TLS ends at the reverse proxy.
app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api/v1/internal", StringComparison.OrdinalIgnoreCase),
    branch => branch.UseHttpsRedirection());
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseApecRequestLogging();
app.UseReadinessOnlyFromLoopback();
app.UseMiddleware<SourceMapBlockingMiddleware>();
app.UseStaticFiles(SpaCaching.Options());
app.UseRouting();
app.UseApecCors(app.Environment);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<ConsentGateMiddleware>();

app.MapApecHealthChecks();
app.MapApiV1();
app.MapApecHubs();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

// Production: the built React SPA lives in wwwroot. Non-API paths fall back to index.html.
if (File.Exists(Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html")))
{
    app.MapFallbackToFile("index.html", SpaCaching.Options()).AllowAnonymous();
}

// Development only (Seed:MigrateOnStartup / Seed:DemoData); a no-op in every other environment.
await app.Services.InitializeDatabaseAsync();

await app.RunAsync();
return 0;

/// <summary>Entry point; public for <c>WebApplicationFactory</c> in integration tests.</summary>
public partial class Program
{
    protected Program()
    {
    }
}
