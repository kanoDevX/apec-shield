using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>Live snapshot of a test (latest counted attempt per student) and the monitor hub's ownership check.</summary>
internal sealed class LiveMonitorService(
    ApecShieldDbContext db,
    OwnedContent owned,
    IHeartbeatTracker heartbeats,
    ExamClock clock) : ILiveMonitorService
{
    public async Task<Result<LiveTestDto>> GetAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await owned.Tests().AsNoTracking()
            .Where(t => t.Id == testId)
            .Select(t => new { t.Id, t.Title, t.ModuleId })
            .SingleOrDefaultAsync(cancellationToken);
        if (test is null)
        {
            return ResultsErrors.TestNotFound;
        }

        var assigned = await db.ModuleStudents.CountAsync(ms => ms.ModuleId == test.ModuleId, cancellationToken);
        var attempts = await db.Attempts.AsNoTracking().Include(a => a.Questions)
            .Where(a => a.TestId == testId && a.Status != AttemptStatus.Voided)
            .ToListAsync(cancellationToken);
        var latest = attempts.GroupBy(a => a.StudentId).Select(g => g.MaxBy(a => a.AttemptNumber)!).ToList();
        var ids = latest.Select(a => a.StudentId).ToList();
        var names = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.FullName, UserName: u.UserName ?? string.Empty), cancellationToken);

        var now = clock.Now;
        var rows = latest
            .Select(a =>
            {
                var (fullName, userName) = names.GetValueOrDefault(a.StudentId, (string.Empty, string.Empty));
                return LiveRows.From(a, fullName, userName, now, heartbeats.IsConnected(a.Id));
            })
            .OrderBy(r => r.FullName, StringComparer.CurrentCulture)
            .ToList();
        var studentsWithAttempt = attempts.Select(a => a.StudentId).Distinct().Count();
        return new LiveTestDto(test.Id, test.Title, now, assigned, Math.Max(0, assigned - studentsWithAttempt),
            latest.Count(a => a.Status.IsFinished()), rows);
    }

    public Task<bool> CanMonitorAsync(Guid teacherId, Guid testId, CancellationToken cancellationToken)
    {
        var roles = ModulePermissions.CollaboratorRolesWith(ModulePermission.Monitor).ToList();
        return db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AnyAsync(t => t.Id == testId
            && db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).Any(m => m.Id == t.ModuleId
                && (m.OwnerTeacherId == teacherId || db.ModuleCollaborators.Any(c => c.ModuleId == m.Id
                    && c.TeacherId == teacherId && roles.Contains(c.Role)))), cancellationToken);
    }

    public async Task<LiveAttemptDto?> RowAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await db.Attempts.AsNoTracking().Include(a => a.Questions)
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken);
        if (attempt is null)
        {
            return null;
        }

        var user = await db.Users.AsNoTracking().Where(u => u.Id == attempt.StudentId)
            .Select(u => new { u.FullName, u.UserName }).SingleOrDefaultAsync(cancellationToken);
        return LiveRows.From(attempt, user?.FullName ?? string.Empty, user?.UserName ?? string.Empty, clock.Now,
            heartbeats.IsConnected(attempt.Id));
    }
}
