using System.Security.Cryptography;
using System.Text;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Security;

/// <summary>HMAC-SHA256 with a secret key: equal IPs give equal hashes, but hashes cannot be reversed by enumeration.</summary>
internal sealed class HmacClientHasher(IOptions<SecurityOptions> options) : IClientHasher
{
    private readonly byte[] _key = SecretKeys.TryDecode(options.Value.IpHashKey, out var key) ? key : [];

    public string? HashIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            return null;
        }

        return Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(ip.Trim())));
    }
}
