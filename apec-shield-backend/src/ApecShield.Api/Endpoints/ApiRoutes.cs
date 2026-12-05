using ApecShield.Api.Endpoints.Admin;
using ApecShield.Api.Endpoints.Ai;
using ApecShield.Api.Endpoints.Auth;
using ApecShield.Api.Endpoints.Content;
using ApecShield.Api.Endpoints.Exam;
using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.Endpoints.Platform;
using ApecShield.Api.ErrorHandling;

namespace ApecShield.Api.Endpoints;

/// <summary>Root route groups. Every endpoint under <c>/api/v1</c> gets CSRF validation for unsafe methods.</summary>
internal static class ApiRoutes
{
    public const string V1Prefix = "/api/v1";

    public static RouteGroupBuilder MapApiV1(this IEndpointRouteBuilder endpoints)
    {
        var v1 = endpoints.MapGroup(V1Prefix).AddEndpointFilter<AntiforgeryFilter>();

        v1.MapAuthEndpoints();
        v1.MapSetupEndpoints();
        v1.MapAdminEndpoints();
        v1.MapContentEndpoints();
        v1.MapStudentEndpoints();
        v1.MapAiCallbackEndpoints();
        v1.MapDocumentVerification();
        v1.MapMeEndpoints();
        v1.MapPublicEndpoints();

        // Unknown API routes return a problem document instead of falling through to the SPA.
        endpoints.MapFallback("/api/{**path}", ResultHttpExtensions.NotFoundProblem).AllowAnonymous();

        return v1;
    }
}
