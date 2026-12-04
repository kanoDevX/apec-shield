using System.Security.Cryptography;
using System.Text;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Per-attempt opaque identifiers for answer options and matching items. A student never sees a real
/// option id or matching pair id: ids are HMAC-SHA256(attemptId, kind, realId) under a key derived
/// (HKDF, own purpose label) from the server secret, so they differ between attempts, cannot be
/// correlated across students and reveal nothing about the option's position in the editor.
/// </summary>
internal sealed class OpaqueIds
{
    private static readonly byte[] Purpose = "apec-shield/attempt-opaque-ids/v1"u8.ToArray();

    private readonly byte[] _key;

    public OpaqueIds(IOptions<SecurityOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!SecretKeys.TryDecode(options.Value.IpHashKey, out var secret) || secret.Length < 32)
        {
            throw new InvalidOperationException("Security:IpHashKey must be a base64 key of at least 32 bytes.");
        }

        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, outputLength: 32, salt: [], info: Purpose);
    }

    /// <summary>Opaque id of a choice / ordering option (a GUID, because choice answers carry GUIDs).</summary>
    public Guid ForOption(Guid attemptId, Guid optionId)
    {
        Span<byte> mac = stackalloc byte[32];
        Mac(attemptId, 'o', optionId.ToString("N"), mac);
        return new Guid(mac[..16]);
    }

    /// <summary>Opaque token of the left (<paramref name="right"/> = false) or right item of a matching pair.</summary>
    public string ForMatchItem(Guid attemptId, string pairId, bool right)
    {
        Span<byte> mac = stackalloc byte[32];
        Mac(attemptId, right ? 'r' : 'l', pairId, mac);
        return Convert.ToBase64String(mac[..15]).Replace('+', '-').Replace('/', '_');
    }

    private void Mac(Guid attemptId, char kind, string value, Span<byte> destination) =>
        HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{attemptId:N}|{kind}|{value}"), destination);
}
