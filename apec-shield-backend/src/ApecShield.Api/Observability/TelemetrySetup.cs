using ApecShield.Infrastructure.Observability;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ApecShield.Api.Observability;

/// <summary>
/// OpenTelemetry (F18): traces of ASP.NET Core, outbound HTTP (the W3C <c>traceparent</c> goes to the AI service), SQL
/// Server, SignalR and the custom <c>ApecShield.Exam</c> source; metrics of the same plus the business meters. Exported
/// over OTLP only when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> (or <c>Observability:OtlpEndpoint</c>) is set. SQL statement
/// text is never recorded with parameter values; health probes are not traced.
/// </summary>
internal static class TelemetrySetup
{
    public const string ServiceName = "apec-shield-api";

    public static WebApplicationBuilder AddApecTelemetry(this WebApplicationBuilder builder)
    {
        var endpoint = OtlpEndpoint(builder.Configuration);
        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName, serviceVersion: typeof(TelemetrySetup).Assembly.GetName().Version?.ToString())
                .AddAttributes([new("deployment.environment.name", builder.Environment.EnvironmentName)]))
            .WithTracing(tracing => tracing
                .AddSource(ApecTelemetry.Name, "Microsoft.AspNetCore.SignalR.Server")
                .AddAspNetCoreInstrumentation(options => options.Filter = http => !http.Request.Path.StartsWithSegments("/health",
                    StringComparison.OrdinalIgnoreCase))
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(ApecTelemetry.Name)
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation());
        if (endpoint is not null)
        {
            telemetry.UseOtlpExporter(OpenTelemetry.Exporter.OtlpExportProtocol.Grpc, endpoint);
        }

        return builder;
    }

    /// <summary>The OTLP collector address, or <see langword="null"/> when telemetry export is off.</summary>
    public static Uri? OtlpEndpoint(IConfiguration configuration)
    {
        var value = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] is { Length: > 0 } fromEnvironment
            ? fromEnvironment
            : configuration["Observability:OtlpEndpoint"]; // compose passes an empty variable when telemetry is off
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null;
    }
}
