using ApecShield.Api.Security;
using Microsoft.AspNetCore.Antiforgery;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>Rejects unsafe requests (POST/PUT/PATCH/DELETE) without a valid CSRF token pair.</summary>
internal sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public const string ErrorCode = "CSRF_TOKEN_INVALID";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var http = context.HttpContext;
        var method = http.Request.Method;
        var unsafeMethod = !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)
            || HttpMethods.IsTrace(method));

        if (unsafeMethod
            && http.GetEndpoint()?.Metadata.GetMetadata<SkipAntiforgeryAttribute>() is null
            && !await antiforgery.IsValidAsync(http))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    [ErrorHandling.ProblemDetailsSetup.CodeKey] = ErrorCode,
                });
        }

        return await next(context);
    }
}
