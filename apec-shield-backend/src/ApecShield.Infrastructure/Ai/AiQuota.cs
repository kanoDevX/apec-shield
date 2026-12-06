using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Settings;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Sums the quota units of the teacher's own (non-automatic) AI jobs since local midnight in the college time zone. The check runs
/// before the request is accepted, so concurrent requests at the limit may exceed it by one — a soft budget.
/// </summary>
internal sealed class AiQuota(
    ApecShieldDbContext db,
    IOptions<AiServiceOptions> options,
    IOptions<CollegeOptions> college,
    ISystemSettings settings,
    TimeProvider time) : IAiQuota
{
    public async Task<AiQuotaStatus> GetAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        var (start, reset) = DayWindow(time.GetUtcNow(), await settings.TimeZoneAsync(college.Value, cancellationToken));
        var used = await db.AiJobs.Where(j => j.RequestedById == teacherId && !j.IsAutomatic && j.CreatedAt >= start)
            .SumAsync(j => j.QuotaUnits, cancellationToken);
        var limit = await settings.GetIntAsync(SettingKeys.AiDailyQuotaPerTeacher, cancellationToken) ?? options.Value.DailyQuotaPerTeacher;
        return new AiQuotaStatus(used, limit, reset);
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
}
