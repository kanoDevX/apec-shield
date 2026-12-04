using System.Net;

namespace ApecShield.Domain.Networks;

/// <summary>
/// CIDR ranges of a <see cref="NamedNetwork"/> (F08). Only canonical ranges are accepted (no host bits set), and a
/// range covering a whole address family (<c>0.0.0.0/0</c>, <c>::/0</c>) is refused because it allows everyone.
/// IPv4 clients that reach the server over IPv6 (<c>::ffff:a.b.c.d</c>) are compared as IPv4.
/// </summary>
public static class NetworkRange
{
    public const string InvalidCode = "NETWORK_CIDR_INVALID";
    public const string TooWideCode = "NETWORK_CIDR_TOO_WIDE";

    /// <summary>The error code for <paramref name="cidr"/>, or <c>null</c> when it is a valid, non-universal range.</summary>
    public static string? Problem(string? cidr)
    {
        if (string.IsNullOrWhiteSpace(cidr) || cidr.Length > Common.DomainLimits.Cidr || !cidr.Contains('/', StringComparison.Ordinal)
            || !IPNetwork.TryParse(cidr.Trim(), out var network))
        {
            return InvalidCode;
        }

        // IPNetwork.TryParse clears host bits silently ("10.12.2.7/24" → 10.12.2.0/24); a typo like that must not
        // quietly widen what the admin meant, so only the canonical base address is accepted.
        var address = cidr.Trim()[..cidr.Trim().IndexOf('/', StringComparison.Ordinal)];
        if (!IPAddress.TryParse(address, out var given) || !given.Equals(network.BaseAddress))
        {
            return InvalidCode;
        }

        return network.PrefixLength == 0 ? TooWideCode : null;
    }

    /// <summary>The canonical text of a valid range (e.g. <c>10.12.2.0/24</c>, IPv6 in lower case).</summary>
    public static string Normalize(string cidr) => IPNetwork.Parse(cidr.Trim()).ToString();

    public static IPNetwork Parse(string cidr) => IPNetwork.Parse(cidr);

    public static bool Contains(IEnumerable<IPNetwork> ranges, IPAddress? address)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        if (address is null)
        {
            return false;
        }

        var normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return ranges.Any(r => r.Contains(normalized));
    }
}
