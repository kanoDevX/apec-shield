using ApecShield.Infrastructure.Options;
using Microsoft.IdentityModel.Tokens;

namespace ApecShield.Infrastructure.Identity.Tokens;

/// <summary>Signing and validation keys with key ids, supporting rotation (current + previous).</summary>
public static class JwtKeys
{
    public static SymmetricSecurityKey Signing(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Key(options.SigningKey, options.KeyId);
    }

    public static IReadOnlyList<SecurityKey> Validation(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var keys = new List<SecurityKey> { Signing(options) };
        if (!string.IsNullOrWhiteSpace(options.PreviousSigningKey))
        {
            keys.Add(Key(options.PreviousSigningKey, options.PreviousKeyId ?? "previous"));
        }

        return keys;
    }

    /// <summary>Validation rules for access tokens (spec §10 #12).</summary>
    public static TokenValidationParameters ValidationParameters(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TokenValidationParameters
        {
            ValidIssuer = options.Issuer,
            ValidAudience = options.Audience,
            IssuerSigningKeys = Validation(options),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AuthClaims.Subject,
            RoleClaimType = AuthClaims.Role,
        };
    }

    private static SymmetricSecurityKey Key(string base64, string keyId)
    {
        if (!SecretKeys.TryDecode(base64, out var bytes) || bytes.Length < JwtOptions.MinimumKeyBytes)
        {
            throw new InvalidOperationException("JWT key must be base64 of at least 32 bytes.");
        }

        return new SymmetricSecurityKey(bytes) { KeyId = keyId };
    }
}
