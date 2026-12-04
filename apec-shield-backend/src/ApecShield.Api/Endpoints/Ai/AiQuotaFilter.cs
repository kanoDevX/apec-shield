using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Features.Ai;

namespace ApecShield.Api.Endpoints.Ai;

/// <summary>
/// Daily per-teacher AI budget: when used up, answers <c>429 AI_QUOTA_EXCEEDED</c> with <c>Retry-After</c> and the
/// reset time (<c>resetsAt</c>, local midnight of the college) before the request is processed.
/// </summary>
internal sealed class AiQuotaFilter(IAiQuota quota, TimeProvider time) : IEndpointFilter
{
    public const string ResetsAtKey = "resetsAt";
    public const string LimitKey = "limit";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var status = await quota.GetAsync(http.User.RequiredUserId(), http.RequestAborted);
        if (!status.IsExceeded)
        {
            return await next(context);
        }

        RateLimiting.SetRetryAfter(http.Response, status.ResetsAt - time.GetUtcNow());
        return TypedResults.Problem(
            statusCode: StatusCodes.Status429TooManyRequests,
            detail: "The daily AI request limit has been reached.",
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [ProblemDetailsSetup.CodeKey] = AiErrors.QuotaExceeded,
                [ResetsAtKey] = status.ResetsAt,
                [LimitKey] = status.Limit,
            });
    }
}
