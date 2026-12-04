using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Ai;

namespace ApecShield.Api.Endpoints.Ai;

/// <summary>
/// <c>POST /api/v1/internal/ai/callbacks</c> — machine-to-machine webhook of the AI service. No user authentication
/// and no CSRF token: it is authenticated by the HMAC signature (<see cref="HmacValidationFilter"/>). The reverse proxy
/// must not route <c>/api/v1/internal/*</c> from the internet.
/// </summary>
internal static class AiCallbackEndpoints
{
    public const string CallbackPath = "/internal/ai/callbacks";

    public static void MapAiCallbackEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapPost(CallbackPath, async (HttpContext http, IAiCallbackHandler handler, CancellationToken ct) =>
                (await handler.HandleAsync(HmacValidationFilter.VerifiedBody(http), ct)).ToHttp())
            .AllowAnonymous()
            .WithMetadata(new SkipAntiforgeryAttribute())
            .AddEndpointFilter<HmacValidationFilter>()
            .ExcludeFromDescription();
    }
}
