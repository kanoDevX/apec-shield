using ApecShield.Api.ErrorHandling;

namespace ApecShield.Api.Endpoints;

/// <summary>Root route groups. Feature endpoints attach to <see cref="MapApiV1"/> in later prompts.</summary>
internal static class ApiRoutes
{
    public const string V1Prefix = "/api/v1";

    public static RouteGroupBuilder MapApiV1(this IEndpointRouteBuilder endpoints)
    {
        var v1 = endpoints.MapGroup(V1Prefix);

        // Unknown API routes return a problem document instead of falling through to the SPA.
        endpoints.MapFallback("/api/{**path}", ResultHttpExtensions.NotFoundProblem);

        return v1;
    }
}
