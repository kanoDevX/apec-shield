using ApecShield.Infrastructure.Identity.Tokens;
using ApecShield.Infrastructure.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace ApecShield.Api.Security;

/// <summary>JWT bearer authentication that reads the access token from the HttpOnly <c>as_access</c> cookie only.</summary>
internal static class AuthenticationSetup
{
    public static IServiceCollection AddApecAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((bearer, jwt, time) =>
            {
                bearer.MapInboundClaims = false; // keep short JWT claim names (sub, role, amr, ...)
                var parameters = JwtKeys.ValidationParameters(jwt.Value);
                // Tokens are issued with the application's TimeProvider; validate their lifetime with the same clock.
                parameters.LifetimeValidator = (notBefore, expires, _, validation) =>
                {
                    var now = time.GetUtcNow().UtcDateTime;
                    return (notBefore is null || notBefore.Value <= now + validation.ClockSkew)
                        && (expires is null || expires.Value >= now - validation.ClockSkew);
                };
                bearer.TokenValidationParameters = parameters;
                bearer.Events = new JwtBearerEvents
                {
                    // Tokens are never accepted from the Authorization header or the query string:
                    // the SPA holds no token in JavaScript-readable storage (spec §10 #12).
                    OnMessageReceived = context =>
                    {
                        context.Token = context.Request.Cookies.TryGetValue(AuthCookies.Access, out var token) ? token : null;
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorization(AuthPolicies.Configure);
        return services;
    }
}
