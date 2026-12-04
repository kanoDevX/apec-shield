using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// The student's view of modules and tests: only modules the student is assigned to, only published or
/// closed tests, each with a state computed from the window and the student's attempts (voided
/// attempts do not count). Window, duration and attempts are the student's own terms (overrides and
/// accommodation, F09); practice tests have no attempt limit (F10).
/// </summary>
internal sealed class StudentTestCatalog(ApecShieldDbContext db, TermsResolver terms, ExamClock clock) : IStudentTestCatalog
{
    public async Task<IReadOnlyList<StudentModuleDto>> ListModulesAsync(Guid studentId, CancellationToken cancellationToken) =>
        await (
            from m in AssignedModules(studentId)
            join teacher in db.Users on m.OwnerTeacherId equals teacher.Id
            orderby m.SubjectName, m.Code
            select new StudentModuleDto(
                m.Id,
                m.SubjectName,
                m.Code,
                teacher.FullName,
                db.Tests.Count(t => t.ModuleId == m.Id && (t.Status == TestStatus.Published || t.Status == TestStatus.Closed))))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StudentTestSummaryDto>> ListTestsAsync(Guid studentId, Guid? moduleId,
        CancellationToken cancellationToken)
    {
        var rows = await VisibleTests(studentId)
            .Where(r => moduleId == null || r.Test.ModuleId == moduleId)
            .OrderBy(r => r.Test.AvailableFrom).ThenBy(r => r.Test.Title)
            .ToListAsync(cancellationToken);
        var testIds = rows.Select(r => r.Test.Id).ToList();
        var attempts = await AttemptsOf(studentId, testIds, cancellationToken);
        var personal = await PersonalWindowsAsync(studentId, testIds, cancellationToken);
        var studentTerms = await terms.LoadAsync(studentId, testIds, cancellationToken);
        var now = clock.Now;
        return rows.Select(r =>
        {
            var mine = attempts.GetValueOrDefault(r.Test.Id) ?? [];
            var own = studentTerms.For(r.Test);
            var (state, activeId) = StateOf(r.Test, mine, now, personal.GetValueOrDefault(r.Test.Id), own);
            return new StudentTestSummaryDto(r.Test.Id, r.Test.ModuleId, r.ModuleName, r.Test.Title, r.Test.Language,
                own.DurationMinutes, own.AvailableFrom, own.AvailableUntil, state, mine.Count, own.MaxAttempts, activeId, r.Test.Kind);
        }).ToList();
    }

    public async Task<Result<StudentTestDetailsDto>> GetTestAsync(Guid studentId, Guid testId, CancellationToken cancellationToken)
    {
        var row = await VisibleTests(studentId).Where(r => r.Test.Id == testId).SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return ExamErrors.NotAssigned;
        }

        var test = row.Test;
        var questionCount = await db.Questions.CountAsync(q => q.TestId == testId && q.DrawRuleId == null, cancellationToken);
        var drawnCount = await db.TestDrawRules.Where(r => r.TestId == testId).SumAsync(r => r.Count, cancellationToken);
        var mine = (await AttemptsOf(studentId, [testId], cancellationToken)).GetValueOrDefault(testId) ?? [];
        var personal = await PersonalWindowsAsync(studentId, [testId], cancellationToken);
        var own = await terms.ResolveAsync(test, studentId, cancellationToken);
        var (state, activeId) = StateOf(test, mine, clock.Now, personal.GetValueOrDefault(testId), own);
        return new StudentTestDetailsDto(
            test.Id, row.ModuleName, test.Title, test.Description, test.Instructions, test.Language, own.DurationMinutes,
            own.AvailableFrom, own.AvailableUntil,
            (test.QuestionsPerAttempt is { } subset ? Math.Min(subset, questionCount) : questionCount) + drawnCount,
            test.NavigationMode, test.AccessCodeHash is not null, state, mine.Count, own.MaxAttempts, activeId,
            ExamRules.ToDto(test, clock.Options.HeartbeatIntervalSeconds), test.Kind, test.RequireSession);
    }

    /// <summary>State precedence: running → restored → upcoming → available → result of the last attempt → missed.</summary>
    internal static (StudentTestState State, Guid? ActiveAttemptId) StateOf(Test test, IReadOnlyList<AttemptRow> attempts,
        DateTimeOffset now, DateTimeOffset? personalUntil = null, AttemptTerms? own = null)
    {
        own ??= AttemptTerms.Resolve(test);
        if (attempts.FirstOrDefault(a => a.Status is AttemptStatus.InProgress or AttemptStatus.Paused) is { } running)
        {
            return (StudentTestState.InProgress, running.Id);
        }

        if (attempts.FirstOrDefault(a => a.Status == AttemptStatus.ResumeAllowed) is { } restored)
        {
            return (StudentTestState.ResumeAllowed, restored.Id);
        }

        if (now < own.AvailableFrom && attempts.Count == 0)
        {
            return (StudentTestState.Upcoming, null);
        }

        if (StartRules.Check(test, own, attempts.Select(a => a.Status), now, personalUntil) is null)
        {
            return (StudentTestState.Available, null);
        }

        if (attempts.Count == 0)
        {
            return (StudentTestState.Missed, null);
        }

        var last = attempts.MaxBy(a => a.AttemptNumber)!;
        return (last.Status.IsTerminated() ? StudentTestState.Terminated : StudentTestState.Completed, null);
    }

    private IQueryable<Domain.Modules.Module> AssignedModules(Guid studentId) =>
        db.Modules.Where(m => db.ModuleStudents.Any(ms => ms.ModuleId == m.Id && ms.StudentId == studentId));

    private IQueryable<TestRow> VisibleTests(Guid studentId) =>
        from t in db.Tests
        join m in AssignedModules(studentId) on t.ModuleId equals m.Id
        where t.Status == TestStatus.Published || t.Status == TestStatus.Closed
        select new TestRow { Test = t, ModuleName = m.SubjectName };

    private async Task<Dictionary<Guid, List<AttemptRow>>> AttemptsOf(Guid studentId, List<Guid> testIds,
        CancellationToken cancellationToken)
    {
        var rows = await db.Attempts.AsNoTracking()
            .Where(a => a.StudentId == studentId && testIds.Contains(a.TestId) && a.Status != AttemptStatus.Voided)
            .Select(a => new AttemptRow(a.Id, a.TestId, a.AttemptNumber, a.Status))
            .ToListAsync(cancellationToken);
        return rows.GroupBy(a => a.TestId).ToDictionary(g => g.Key, g => g.ToList());
    }

    private async Task<Dictionary<Guid, DateTimeOffset?>> PersonalWindowsAsync(Guid studentId, List<Guid> testIds,
        CancellationToken cancellationToken) =>
        await db.TestStudentOverrides.AsNoTracking()
            .Where(o => o.StudentId == studentId && testIds.Contains(o.TestId))
            .ToDictionaryAsync(o => o.TestId, o => o.AvailableUntil, cancellationToken);

    internal sealed record AttemptRow(Guid Id, Guid TestId, int AttemptNumber, AttemptStatus Status);

    private sealed class TestRow
    {
        public required Test Test { get; init; }

        public required string ModuleName { get; init; }
    }
}
