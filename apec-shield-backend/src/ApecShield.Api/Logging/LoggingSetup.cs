using System.Security.Claims;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace ApecShield.Api.Logging;

/// <summary>
/// Structured JSON logging with redaction. Request bodies, headers, cookies and query strings are
/// never logged — only method, route template, status, duration, user id and trace id.
/// </summary>
internal static class LoggingSetup
{
    public static WebApplicationBuilder AddApecLogging(this WebApplicationBuilder builder)
    {
        var otlp = Observability.TelemetrySetup.OtlpEndpoint(builder.Configuration);
        builder.Services.AddSerilog((services, configuration) => configuration
            .WriteTo.Logger(sink => ExportToOtlp(sink, otlp))
            .ReadFrom.Configuration(builder.Configuration)
            .ReadFrom.Services(services)
            .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Destructure.With<SensitiveDataDestructuringPolicy>()
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithProperty("Application", "ApecShield.Api")
            .WriteTo.Console(new RenderedCompactJsonFormatter()),
            // The host owns its logger; the process-wide static Log.Logger is left alone, so nothing can log
            // around the configured sinks and enrichers (and test hosts in one process stay separate).
            preserveStaticLogger: true);

        return builder;
    }

    /// <summary>Logs go to the OTLP collector too (correlated with traces) when one is configured (F18).</summary>
    private static void ExportToOtlp(LoggerConfiguration sink, Uri? endpoint)
    {
        if (endpoint is null)
        {
            return;
        }

        sink.WriteTo.OpenTelemetry(options =>
        {
            options.Endpoint = endpoint.ToString();
            options.Protocol = Serilog.Sinks.OpenTelemetry.OtlpProtocol.Grpc;
            options.ResourceAttributes = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["service.name"] = Observability.TelemetrySetup.ServiceName,
            };
        });
    }

    public static IApplicationBuilder UseApecRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.Logger = app.ApplicationServices.GetRequiredService<Serilog.ILogger>();
            options.MessageTemplate = "HTTP {RequestMethod} {RouteTemplate} responded {StatusCode} in {Elapsed:0.0} ms";
            options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
            {
                // Route template ("/api/v1/tests/{testId}") keeps ids and query strings out of the message.
                var template = (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
                diagnostics.Set("RouteTemplate", template);
                diagnostics.Set("TraceId", httpContext.TraceIdentifier);

                var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? httpContext.User.FindFirstValue("sub");
                if (userId is not null)
                {
                    diagnostics.Set("UserId", userId);
                }
            };
            options.GetLevel = (httpContext, _, exception) =>
                exception is not null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError
                    ? LogEventLevel.Error
                    : LogEventLevel.Information;
        });
}
