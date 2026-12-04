using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using ApecShield.Domain.Sessions;
using Microsoft.AspNetCore.DataProtection;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>
/// The rotating room PIN of a classroom session (F07), RFC 6238 style: HMAC-SHA256 over the 30-second time step with
/// the session's 160-bit secret, dynamic truncation to 6 digits. The current step and one step either side are
/// accepted (a student typing during the change-over). The secret is stored protected by the data-protection key
/// ring, so a database copy alone does not reveal PINs.
/// </summary>
internal sealed class SessionPins(IDataProtectionProvider protection, TimeProvider time)
{
    public const int StepSeconds = 30;
    private const int SecretBytes = 20;
    private const int Window = 1;

    private readonly IDataProtector _protector = protection.CreateProtector("ApecShield.ExamSessionPin.v1");

    public byte[] NewProtectedSecret() => _protector.Protect(RandomNumberGenerator.GetBytes(SecretBytes));

    public (string Pin, DateTimeOffset ValidUntil) Current(ExamSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var now = time.GetUtcNow();
        var step = StepAt(now);
        return (Compute(_protector.Unprotect(session.PinSecret), step),
            DateTimeOffset.FromUnixTimeSeconds((step + 1) * StepSeconds));
    }

    /// <summary>Whether <paramref name="pin"/> is the session's PIN for the current step or a neighbouring one.</summary>
    public bool Matches(ExamSession session, string pin)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (pin is not { Length: 6 } || !pin.All(char.IsAsciiDigit))
        {
            return false;
        }

        var secret = _protector.Unprotect(session.PinSecret);
        var current = StepAt(time.GetUtcNow());
        var expected = System.Text.Encoding.ASCII.GetBytes(pin);
        var matched = false;
        for (var offset = -Window; offset <= Window; offset++)
        {
            // Every candidate is compared (no early exit) so timing does not reveal the matching step.
            matched |= CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(Compute(secret, current + offset)), expected);
        }

        return matched;
    }

    public static long StepAt(DateTimeOffset at) => at.ToUnixTimeSeconds() / StepSeconds;

    public static string Compute(byte[] secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[32];
        HMACSHA256.HashData(secret, counter, hash);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }
}
