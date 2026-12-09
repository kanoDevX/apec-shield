using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Tests;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

internal sealed class TeacherOverviewService(ApecShieldDbContext db, OwnedContent owned, TimeProvider time) : ITeacherOverviewService
{
    private const int MaxTodayRows = 50;
    private static readonly TimeSpan MaxLookAhead = TimeSpan.FromDays(2);

    public async Task<IReadOnlyList<TodayTestDto>> TodayAsync(DateTimeOffset? until, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var limit = until is { } u && u > now ? u : now.AddDays(1);
        if (limit - now > MaxLookAhead)
        {
            limit = now + MaxLookAhead;
        }

        var active = AttemptStatusRules.Active;
        return await owned.Tests(includeArchived: false)
            .Where(t => t.Status == TestStatus.Published && t.AvailableUntil > now && t.AvailableFrom < limit)
            .OrderBy(t => t.AvailableFrom).ThenBy(t => t.Title)
            .Take(MaxTodayRows)
            .Select(t => new TodayTestDto(
                t.Id,
                t.ModuleId,
                db.Modules.Where(m => m.Id == t.ModuleId).Select(m => m.SubjectName).FirstOrDefault() ?? string.Empty,
                t.Title,
                t.AvailableFrom,
                t.AvailableUntil,
                t.DurationMinutes,
                t.AvailableFrom <= now,
                db.Attempts.Count(a => a.TestId == t.Id && active.Contains(a.Status))))
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<IReadOnlyList<TestProgressDto>>> ProgressAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        if (!await owned.IsModuleAsync(moduleId, cancellationToken))
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var finished = AttemptStatusRules.Finished;
        var active = AttemptStatusRules.Active;
        var assigned = await db.ModuleStudents.CountAsync(s => s.ModuleId == moduleId, cancellationToken);
        var rows = await owned.Tests().Where(t => t.ModuleId == moduleId)
            .Select(t => new TestProgressDto(
                t.Id,
                db.Attempts.Where(a => a.TestId == t.Id && !a.IsPractice && finished.Contains(a.Status)).Select(a => a.StudentId).Distinct().Count(),
                assigned,
                db.Attempts.Count(a => a.TestId == t.Id && (a.CheatingSuspected || a.Status == AttemptStatus.TerminatedViolation)),
                db.Attempts.Count(a => a.TestId == t.Id && active.Contains(a.Status))))
            .ToListAsync(cancellationToken);
        return rows;
    }
}
