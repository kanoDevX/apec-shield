using System.Diagnostics;

namespace ApecShield.Api.ErrorHandling;

/// <summary>Configures RFC 9457 problem details: every error carries a stable <c>code</c> and a <c>traceId</c>.</summary>
internal static class ProblemDetailsSetup
{
    public const string CodeKey = "code";
    public const string TraceIdKey = "traceId";
    public const string ErrorsKey = "errors";

    public static IServiceCollection AddApecProblemDetails(this IServiceCollection services) =>
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var status = problem.Status ?? context.HttpContext.Response.StatusCode;

            problem.Extensions.TryAdd(CodeKey, ErrorCodes.ForStatus(status));
            problem.Extensions[TraceIdKey] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;

            // Never leak exception details, request paths or framework internals to clients.
            problem.Extensions.Remove("exception");
            problem.Instance = null;
        });
}
