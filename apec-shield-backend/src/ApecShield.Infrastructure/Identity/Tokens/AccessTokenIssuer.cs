using System.Security.Claims;
using ApecShield.Application.Features.Auth;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ApecShield.Infrastructure.Identity.Tokens;

/// <summary>Creates short-lived HS256 access tokens with a <c>kid</c> header.</summary>
public sealed class AccessTokenIssuer(IOptions<JwtOptions> options, TimeProvider time)
{
    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public (string Token, DateTimeOffset ExpiresAt) Issue(AppUser user, string role, SessionScope scope, bool mfaVerified)
    {
        ArgumentNullException.ThrowIfNull(user);
        var settings = options.Value;
        var now = time.GetUtcNow();
        var expires = now.AddMinutes(settings.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(AuthClaims.Subject, user.Id.ToString()),
            new(AuthClaims.Role, role),
            new(AuthClaims.Language, Application.Common.LanguageCodes.FromContentLanguage(user.PreferredLanguage)),
            new(AuthClaims.SecurityStamp, user.SecurityStamp ?? string.Empty),
            new(AuthClaims.TokenId, Guid.NewGuid().ToString("N")),
            new(AuthClaims.AuthenticationMethod, mfaVerified ? AuthClaims.MethodMfa : AuthClaims.MethodSingleFactor),
        };

        if (scope == SessionScope.PasswordChange)
        {
            claims.Add(new Claim(AuthClaims.Scope, AuthClaims.ScopePasswordChange));
        }
        else if (scope == SessionScope.MfaEnroll)
        {
            claims.Add(new Claim(AuthClaims.Scope, AuthClaims.ScopeMfaEnroll));
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(JwtKeys.Signing(settings), SecurityAlgorithms.HmacSha256),
        });

        return (token, expires);
    }
}
