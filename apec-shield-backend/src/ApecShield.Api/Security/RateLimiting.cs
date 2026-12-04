using System.Globalization;
using System.Threading.RateLimiting;
using ApecShield.Api.ErrorHandling;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ApecShield.Api.Security;

/// <summary>Named rate-limit policies and the global API budget. Rejections are 429 problems with <c>Retry-After</c>.</summary>
internal static class RateLimiting
{
    public const string Login = "login";
    public const string Mfa = "mfa";
    public const string Setup = "setup";
    public const string ExamAnswer = "exam-answer";
    public const string Ai = "ai";

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddApecRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitOptions>()
            .Bind(configuration.GetSection(RateLimitOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = OnRejectedAsync;

            options.AddPolicy(Login, http => PerMinute($"login:{ClientKey(http)}", Limits(http).LoginPerIp));
            options.AddPolicy(Setup, http => PerMinute($"setup:{ClientKey(http)}", Limits(http).Setup));
            options.AddPolicy(Mfa, http => PerMinute($"mfa:{MfaKey(http)}", Limits(http).Mfa));
            options.AddPolicy(ExamAnswer, http => PerMinute($"answer:{UserOrClientKey(http)}", Limits(http).ExamAnswers));
            options.AddPolicy(Ai, http => PerMinute($"ai:{UserOrClientKey(http)}", Limits(http).Ai));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                    ? PerMinute($"api:{UserOrClientKey(http)}", Limits(http).Api)
                    : RateLimitPartition.GetNoLimiter(string.Empty));
        });
    }

    /// <summary>Sets <c>Retry-After</c> (seconds) on a 429 produced by an application-level limiter.</summary>
    public static void SetRetryAfter(HttpResponse response, TimeSpan retryAfter)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
    }

    private static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : Window;
        SetRetryAfter(context.HttpContext.Response, retryAfter);

        var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Extensions = { [ProblemDetailsSetup.CodeKey] = ErrorCodes.RateLimited },
            },
        });
    }

    private static RateLimitPartition<string> PerMinute(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = Window,
            QueueLimit = 0,
            AutoReplenishment = true,
        });

    private static RateLimitOptions Limits(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    private static string ClientKey(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string UserOrClientKey(HttpContext http) =>
        http.User.UserId() is { } userId ? $"u:{userId:N}" : $"ip:{ClientKey(http)}";

    /// <summary>The pending login (MFA ticket) when present, otherwise the signed-in user, otherwise the IP.</summary>
    private static string MfaKey(HttpContext http)
    {
        if (http.Request.Cookies.TryGetValue(AuthCookies.MfaTicket, out var ticket) && !string.IsNullOrEmpty(ticket))
        {
            return $"t:{Infrastructure.Security.TokenHashing.Sha256Hex(ticket)}";
        }

        return UserOrClientKey(http);
    }
}
