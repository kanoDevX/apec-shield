using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ApecShield.Application.Features.Tests;

namespace ApecShield.Infrastructure.Content;

/// <summary>PBKDF2-HMAC-SHA256 with a random salt; format <c>v1$iterations$salt$hash</c>. Codes are case-insensitive.</summary>
internal sealed class AccessCodeHasher : IAccessCodeHasher
{
    public const int Iterations = 100_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const string Version = "v1";

    public string Hash(string accessCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessCode);
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Derive(accessCode, salt, Iterations);
        return string.Join('$', Version, Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public bool Verify(string? storedHash, string? presented)
    {
        if (string.IsNullOrEmpty(storedHash) || string.IsNullOrEmpty(presented))
        {
            return false;
        }

        var parts = storedHash.Split('$');
        if (parts.Length != 4 || !string.Equals(parts[0], Version, StringComparison.Ordinal)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations is < 10_000 or > 10_000_000)
        {
            return false;
        }

        var expected = Convert.FromBase64String(parts[3]);
        var actual = Derive(presented, Convert.FromBase64String(parts[2]), iterations);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static byte[] Derive(string code, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant()), salt, iterations,
            HashAlgorithmName.SHA256, HashBytes);
}
