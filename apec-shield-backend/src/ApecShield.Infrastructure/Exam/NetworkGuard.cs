using System.Net;
using ApecShield.Domain.Networks;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Network restriction of a test (F08): the client address must lie inside one of the test's named networks. The
/// address is the one the forwarded-headers middleware settled on, which trusts <c>X-Forwarded-For</c> only from
/// configured proxies. Ranges are cached per test for a few seconds (every exam request is checked).
/// </summary>
internal sealed class NetworkGuard(ApecShieldDbContext db, IMemoryCache cache)
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(15);

    public async Task<bool> AllowsAsync(Guid testId, IPAddress? address, CancellationToken cancellationToken)
    {
        var ranges = await RangesAsync(testId, cancellationToken);
        return ranges.Count == 0 || NetworkRange.Contains(ranges, address);
    }

    public async Task<IReadOnlyList<IPNetwork>> RangesAsync(Guid testId, CancellationToken cancellationToken)
    {
        var key = $"test-networks:{testId:N}";
        if (cache.TryGetValue(key, out IReadOnlyList<IPNetwork>? cached) && cached is not null)
        {
            return cached;
        }

        var cidrs = await (
                from link in db.TestAllowedNetworks
                join network in db.NamedNetworks on link.NetworkId equals network.Id
                where link.TestId == testId
                select network.Cidrs)
            .ToListAsync(cancellationToken);
        IReadOnlyList<IPNetwork> ranges = cidrs.SelectMany(c => c).Select(NetworkRange.Parse).ToList();
        cache.Set(key, ranges, CacheFor);
        return ranges;
    }

    /// <summary>Drops cached ranges after an Admin changed networks or a teacher changed a test's networks.</summary>
    public void Forget(Guid testId) => cache.Remove($"test-networks:{testId:N}");
}
