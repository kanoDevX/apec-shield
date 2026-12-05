using System.Globalization;
using System.Threading.RateLimiting;
using ApecShield.Api.ErrorHandling;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ApecShield.Api.Security;

/// <summary>
/// Named rate-limit policies and the global API budget (backend prompt 08 §3). Rejections are 429
/// problems with the code <c>RATE_LIMITED</c> and <c>Retry-After</c>.
/// </summary>
internal static class RateLimiting
{
    public const string Login = "login";
    public const string Mfa = "mfa";
    public const string Setup = "setup";
    public const string ExamAnswer = "exam-answer";
    public const string ExamViolation = "exam-violation";
    public const string Upload = "upload";
    public const string Ai = "ai";
    public const string Export = "export";
    public const string DocumentVerify = "document-verify";
    public const string PublicInfo = "public-info";

    /// <summary>Route value that identifies the attempt in <c>/me/attempts/{id}/…</c>.</summary>
    private const string AttemptRouteValue = "id";

    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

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

            options.AddPolicy(Login, http => Fixed($"login:{ClientKey(http)}", Limits(http).LoginPerIp, Minute));
            options.AddPolicy(Setup, http => Fixed($"setup:{ClientKey(http)}", Limits(http).SetupPerHour, Hour));
            options.AddPolicy(Mfa, http => Fixed($"mfa:{MfaKey(http)}", Limits(http).Mfa, Minute));
            options.AddPolicy(ExamAnswer, http => Fixed($"answer:{AttemptKey(http)}", Limits(http).ExamAnswers, Minute));
            options.AddPolicy(ExamViolation, http => Fixed($"violation:{AttemptKey(http)}", Limits(http).ExamViolations, Minute));
            options.AddPolicy(Upload, http => Fixed($"upload:{UserOrClientKey(http)}", Limits(http).Uploads, Minute));
            options.AddPolicy(Ai, http => Fixed($"ai:{UserOrClientKey(http)}", Limits(http).Ai, Minute));
            options.AddPolicy(Export, http => Fixed($"export:{UserOrClientKey(http)}", Limits(http).Exports, Minute));
            options.AddPolicy(DocumentVerify, http => Fixed($"verify:{ClientKey(http)}", Limits(http).DocumentVerify, Minute));
            options.AddPolicy(PublicInfo, http => Fixed($"public:{ClientKey(http)}", Limits(http).PublicInfo, Minute));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                    ? Fixed($"api:{UserOrClientKey(http)}", Limits(http).Api, Minute)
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
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : Minute;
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

    private static RateLimitPartition<string> Fixed(string key, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true,
        });

    private static RateLimitOptions Limits(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    private static string ClientKey(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string UserOrClientKey(HttpContext http) =>
        http.User.UserId() is { } userId ? $"u:{userId:N}" : $"ip:{ClientKey(http)}";

    /// <summary>The attempt in the route; the caller when the route has none (ownership is checked by the handler).</summary>
    private static string AttemptKey(HttpContext http) =>
        http.Request.RouteValues.TryGetValue(AttemptRouteValue, out var id) && Guid.TryParse(id as string, out var attemptId)
            ? $"a:{attemptId:N}"
            : UserOrClientKey(http);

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
