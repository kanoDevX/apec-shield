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
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false; // keep short JWT claim names (sub, role, amr, ...)
                bearer.TokenValidationParameters = JwtKeys.ValidationParameters(jwt.Value);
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
