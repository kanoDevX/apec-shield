using System.ComponentModel.DataAnnotations;
using ApecShield.Application.Common.Logging;

namespace ApecShield.Infrastructure.Options;

/// <summary>Keys for keyed hashes of client metadata (IP addresses are never stored in clear text).</summary>
public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>Base64 key (≥ 32 bytes) for HMAC-SHA256 of IP addresses.</summary>
    [Sensitive]
    [Required]
    public string IpHashKey { get; set; } = string.Empty;
}
