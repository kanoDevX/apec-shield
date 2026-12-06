using ApecShield.Infrastructure.Ai.Assist;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Exam;
using ApecShield.Infrastructure.Ai.Background;
using ApecShield.Infrastructure.Ai.Import;
using ApecShield.Infrastructure.Ai.Results;
using ApecShield.Infrastructure.Ai.Signing;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai;

/// <summary>Registers the AI gateway: options, the signed typed client, background dispatch and the teacher services.</summary>
internal static class AiServiceRegistration
{
    public const string InboundSecretVariable = "AI_INBOUND_SECRET";
    public const string CallbackSecretVariable = "API_CALLBACK_SECRET";
    public const string PepperVariable = "PSEUDONYM_PEPPER";
    public const string PreviousCallbackSecretVariable = "API_CALLBACK_SECRET_PREVIOUS";

    public static IServiceCollection AddAiGateway(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiServiceOptions>()
            .Bind(configuration.GetSection(AiServiceOptions.SectionName))
            .Configure(options =>
            {
                // Spec names: plain environment variables win over the configuration section.
                options.InboundSecret = configuration[InboundSecretVariable] ?? options.InboundSecret;
                options.CallbackSecret = configuration[CallbackSecretVariable] ?? options.CallbackSecret;
                options.PseudonymPepper = configuration[PepperVariable] ?? options.PseudonymPepper;
                options.PreviousCallbackSecret = configuration[PreviousCallbackSecretVariable] ?? options.PreviousCallbackSecret;
            })
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AiServiceOptions>, AiServiceOptionsValidator>();

        services.AddAiClient();

        services.AddSingleton<IPseudonymizer, HmacPseudonymizer>();
        services.AddSingleton<IAiTextSanitizer, AiTextSanitizer>();
        services.AddSingleton<AiDispatchQueue>();
        services.AddSingleton<AiWorkSignal>();
        services.AddSingleton<AiJobRunner>();
        services.AddScoped<IAttemptAnalysisScheduler, AiAnalysisTrigger>();

        services.AddScoped<AiJobEvents>();
        services.AddScoped<AiJobRegistry>();
        services.AddScoped<AiRequestLoader>();
        services.AddScoped<AiJobDispatcher>();
        services.AddScoped<AiResultApplier>();
        services.AddScoped<AiAnalysisPlanner>();
        services.AddScoped<AiStaleJobChecker>();
        services.AddScoped<AiImportFileCleaner>();
        services.AddScoped<AiImportFileStore>();
        services.AddScoped<IAiCallbackHandler, AiCallbackHandler>();
        services.AddScoped<IAiImportService, AiImportService>();
        services.AddScoped<IAiJobService, AiJobService>();
        services.AddScoped<IIntegrityReportService, IntegrityReportService>();
        services.AddScoped<IAiQuota, AiQuota>();
        services.AddScoped<AiAssistResults>();
        services.AddScoped<QualityReviewBuilder>();
        services.AddScoped<EssayAssistBuilder>();
        services.AddScoped<IAiAssistService, AiAssistService>();
        services.AddScoped<ITranslatedTestService, TranslatedTestService>();
        services.AddScoped<IQualityReportService, QualityReportService>();
        services.AddScoped<IEssaySuggestionService, EssaySuggestionService>();

        services.AddHostedService<AiDispatchService>();
        services.AddHostedService<AiMaintenanceService>();
        return services;
    }

    /// <summary>
    /// Typed client: base address only from validated options (SSRF), no redirects, no cookies. Handler order —
    /// resilience (total timeout, retry with jitter honouring Retry-After, circuit breaker) wraps the signing handler,
    /// so each retry is signed with a fresh timestamp and nonce.
    /// </summary>
    private static void AddAiClient(this IServiceCollection services)
    {
        services.AddTransient<HmacSigningHandler>();
        services.AddHttpClient<IAiServiceClient, AiServiceClient>(AiServiceClient.HttpClientName, (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<AiServiceOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
                client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds + 5);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            })
            .AddStandardResilienceHandler()
            .Configure((HttpStandardResilienceOptions resilience, IServiceProvider sp) =>
            {
                var options = sp.GetRequiredService<IOptions<AiServiceOptions>>().Value;
                var total = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
                resilience.TotalRequestTimeout.Timeout = total;
                resilience.AttemptTimeout.Timeout = TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(10).Ticks, total.Ticks / 2));
                resilience.Retry.MaxRetryAttempts = 2;
                resilience.Retry.Delay = TimeSpan.FromMilliseconds(options.HttpRetryBaseDelayMilliseconds);
                resilience.CircuitBreaker.SamplingDuration = resilience.AttemptTimeout.Timeout * 3;
            });
        services.AddHttpClient(AiServiceClient.HttpClientName).AddHttpMessageHandler<HmacSigningHandler>();
    }
}
