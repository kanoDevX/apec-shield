using System.Threading.RateLimiting;

namespace ApecShield.Infrastructure.Identity.Services;

/// <summary>
/// Per-(client + user name) limiter for password attempts: 5 per minute (spec §10 #07). The
/// per-IP limit (20/min) is enforced by the ASP.NET Core rate limiter on the endpoint.
/// </summary>
public sealed class LoginThrottle : IDisposable
{
    public const int PermitsPerMinute = 5;

    private readonly PartitionedRateLimiter<string> _limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = PermitsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        }), StringComparer.Ordinal);

    /// <summary>Returns <c>false</c> when the caller exceeded the limit for this user name.</summary>
    public bool TryAcquire(string clientPartition, string normalizedUserName)
    {
        using var lease = _limiter.AttemptAcquire($"{clientPartition}|{normalizedUserName}");
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
