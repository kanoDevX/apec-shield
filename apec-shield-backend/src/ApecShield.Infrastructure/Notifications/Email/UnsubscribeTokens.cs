using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Notifications.Email;

/// <summary>
/// One-click unsubscribe tokens (spec §14 #18): <c>base64url(userId|eventType|exp).base64url(HMAC-SHA256)</c> under a key
/// derived (HKDF, own purpose label) from the server secret. <c>*</c> as event type means every e-mail. Valid 60 days.
/// </summary>
internal sealed class UnsubscribeTokens
{
    public const string AllEvents = "*";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(60);
    private static readonly byte[] Purpose = "apec-shield/email-unsubscribe/v1"u8.ToArray();

    private readonly byte[] _key;

    public UnsubscribeTokens(IOptions<SecurityOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!SecretKeys.TryDecode(options.Value.IpHashKey, out var secret) || secret.Length < 32)
        {
            throw new InvalidOperationException("Security:IpHashKey must be a base64 key of at least 32 bytes.");
        }

        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, outputLength: 32, salt: [], info: Purpose);
    }

    public string Create(Guid userId, string eventType, DateTimeOffset now)
    {
        var payload = Encoding.UTF8.GetBytes(
            $"{userId:N}|{eventType}|{(now + Lifetime).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}");
        return $"{Base64Url.EncodeToString(payload)}.{Base64Url.EncodeToString(HMACSHA256.HashData(_key, payload))}";
    }

    /// <summary>The user and event type of a valid, unexpired token; otherwise <see langword="null"/>.</summary>
    public (Guid UserId, string EventType)? Read(string? token, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 512 || token.Split('.') is not [var body, var mac])
        {
            return null;
        }

        byte[] payload;
        byte[] signature;
        try
        {
            payload = Base64Url.DecodeFromChars(body);
            signature = Base64Url.DecodeFromChars(mac);
        }
        catch (FormatException)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(signature, HMACSHA256.HashData(_key, payload)))
        {
            return null;
        }

        var parts = Encoding.UTF8.GetString(payload).Split('|');
        return parts.Length == 3 && Guid.TryParseExact(parts[0], "N", out var userId)
            && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var exp)
            && now.ToUnixTimeSeconds() < exp
            ? (userId, parts[1])
            : null;
    }
}
