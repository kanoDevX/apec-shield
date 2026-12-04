using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Ai;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Counts the teacher's own (non-automatic) AI jobs since local midnight in the college time zone. The check runs
/// before the request is accepted, so concurrent requests at the limit may exceed it by one — a soft budget.
/// </summary>
internal sealed class AiQuota(
    ApecShieldDbContext db,
    IOptions<AiServiceOptions> options,
    IOptions<CollegeOptions> college,
    TimeProvider time) : IAiQuota
{
    public async Task<AiQuotaStatus> GetAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        var (start, reset) = DayWindow(time.GetUtcNow(), ZoneOf(college.Value.TimeZone));
        var used = await db.AiJobs.CountAsync(
            j => j.RequestedById == teacherId && !j.IsAutomatic && j.CreatedAt >= start, cancellationToken);
        return new AiQuotaStatus(used, options.Value.DailyQuotaPerTeacher, reset);
    }

    /// <summary>The local calendar day containing <paramref name="now"/>, as UTC instants.</summary>
    internal static (DateTimeOffset Start, DateTimeOffset End) DayWindow(DateTimeOffset now, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var localDate = TimeZoneInfo.ConvertTime(now, zone).Date;
        var start = new DateTimeOffset(localDate, zone.GetUtcOffset(localDate));
        var nextDate = localDate.AddDays(1);
        var end = new DateTimeOffset(nextDate, zone.GetUtcOffset(nextDate));
        return (start.ToUniversalTime(), end.ToUniversalTime());
    }

    private static TimeZoneInfo ZoneOf(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : TimeZoneInfo.Utc;
}
