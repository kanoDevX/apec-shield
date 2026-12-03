using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace ApecShield.Infrastructure.Identity.Mfa;

/// <summary>RFC 6238 TOTP: HMAC-SHA1, 6 digits, 30-second steps, accepted window ±1 step.</summary>
public static class Totp
{
    public const int StepSeconds = 30;
    public const int Window = 1;

    public static long StepAt(DateTimeOffset time) => time.ToUnixTimeSeconds() / StepSeconds;

    /// <summary>Returns the matched time step, or <c>null</c> when the code is wrong.</summary>
    public static long? Verify(string base32Key, string? code, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 6 || !code.All(char.IsAsciiDigit))
        {
            return null;
        }

        var key = Base32.Decode(base32Key);
        var current = StepAt(now);
        long? matched = null;
        for (var offset = -Window; offset <= Window; offset++)
        {
            var step = current + offset;
            // Compare every candidate (no early exit) to keep timing independent of the matching step.
            if (CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.ASCII.GetBytes(Compute(key, step)), System.Text.Encoding.ASCII.GetBytes(code)))
            {
                matched = step;
            }
        }

        return matched;
    }

    public static string Compute(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        // RFC 6238 / all authenticator apps use HMAC-SHA1. HMAC-SHA1 is not affected by SHA-1 collision attacks.
#pragma warning disable CA5350, S4790 // Required by the TOTP standard for interoperability with authenticator apps.
        var hash = HMACSHA1.HashData(key, counter);
#pragma warning restore CA5350, S4790
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }
}
