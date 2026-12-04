using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ApecShield.Infrastructure.Ai.Signing;

/// <summary>
/// The request signature shared by the API and the AI service (spec §12.1):
/// <c>v1=hex(HMAC_SHA256(secret, "{timestamp}.{nonce}.{METHOD}.{path}.{hex(SHA256(body))}"))</c>.
/// </summary>
public static class HmacSignature
{
    public const string KeyIdHeader = "X-AS-KeyId";
    public const string TimestampHeader = "X-AS-Timestamp";
    public const string NonceHeader = "X-AS-Nonce";
    public const string SignatureHeader = "X-AS-Signature";
    public const string Version = "v1=";

    /// <summary>Largest accepted difference between the sender's and the receiver's clock.</summary>
    public static readonly TimeSpan MaxClockSkew = TimeSpan.FromSeconds(300);

    public static string Compute(ReadOnlySpan<byte> secret, long timestamp, string nonce, string method, string path,
        ReadOnlySpan<byte> body)
    {
        ArgumentNullException.ThrowIfNull(nonce);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(path);
        var bodyHash = Convert.ToHexStringLower(SHA256.HashData(body));
        var canonical = string.Create(CultureInfo.InvariantCulture,
            $"{timestamp}.{nonce}.{method.ToUpperInvariant()}.{path}.{bodyHash}");
        return Version + Convert.ToHexStringLower(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(canonical)));
    }

    /// <summary>Constant-time comparison of a received signature header with the expected value.</summary>
    public static bool Matches(string expected, string? received)
    {
        ArgumentNullException.ThrowIfNull(expected);
        if (received is null)
        {
            return false;
        }

        var left = Encoding.ASCII.GetBytes(expected);
        var right = Encoding.ASCII.GetBytes(received.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(left, right);
    }
}
