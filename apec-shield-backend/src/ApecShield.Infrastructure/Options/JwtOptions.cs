using System.ComponentModel.DataAnnotations;
using ApecShield.Application.Common.Logging;

namespace ApecShield.Infrastructure.Options;

/// <summary>Signing settings for access tokens (spec §10 #12).</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Minimum key size in bytes (256 bits).</summary>
    public const int MinimumKeyBytes = 32;

    [Required]
    public string Issuer { get; set; } = "apec-shield";

    [Required]
    public string Audience { get; set; } = "apec-shield-web";

    /// <summary>Key id of <see cref="SigningKey"/>, written to the token header for rotation.</summary>
    [Required]
    public string KeyId { get; set; } = "k1";

    /// <summary>Base64-encoded random key, at least 32 bytes. Comes from env/secret store only.</summary>
    [Sensitive]
    [Required]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Previous key (base64) still accepted for validation during rotation.</summary>
    [Sensitive]
    public string? PreviousSigningKey { get; set; }

    public string? PreviousKeyId { get; set; }

    [Range(1, 60)]
    public int AccessTokenMinutes { get; set; } = 10;
}
