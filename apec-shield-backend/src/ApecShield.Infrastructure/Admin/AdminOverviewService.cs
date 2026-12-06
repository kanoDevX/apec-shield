using ApecShield.Application.Features.Admin.Overview;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Compliance.Legal;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

/// <summary>
/// Dashboard counters, plus the compliance warnings (spec §14 #16, #17): business details still empty and minors who cannot
/// sign in until their guardian consent is recorded.
/// </summary>
internal sealed class AdminOverviewService(ApecShieldDbContext db, ISystemSettings settings, TimeProvider time) : IAdminOverviewService
{
    public async Task<AdminOverviewDto> GetAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var roles = await db.UserRoles.GroupBy(r => r.RoleId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(r => r.Key, r => r.Count, cancellationToken);
        var inactive = await db.Users.CountAsync(u => !u.IsActive, cancellationToken);
        var locked = await db.Users.CountAsync(u => u.LockoutEnd != null && u.LockoutEnd > now, cancellationToken);
        var active = AttemptStatusRules.Active.ToList();
        var activeAttempts = await db.Attempts.CountAsync(a => active.Contains(a.Status), cancellationToken);
        var jobs = await db.AiJobs.GroupBy(j => j.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(j => j.Key, j => j.Count, cancellationToken);
        var since = now.AddHours(-24);
        var failed = await db.AiJobs.CountAsync(j => j.Status == AiJobStatus.Failed && j.CompletedAt >= since, cancellationToken);
        var minors = await db.Users.CountAsync(u => u.IsMinor && !u.GuardianConsentOnFile && u.IsActive && u.AnonymisedAt == null,
            cancellationToken);

        return new AdminOverviewDto(
            roles.GetValueOrDefault(RoleSeed.TeacherId),
            roles.GetValueOrDefault(RoleSeed.StudentId),
            inactive,
            locked,
            activeAttempts,
            jobs.GetValueOrDefault(AiJobStatus.Queued),
            jobs.GetValueOrDefault(AiJobStatus.Processing),
            failed,
            now,
            await LegalStartupService.MissingBusinessDetailsAsync(settings, cancellationToken),
            minors);
    }
}
