using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Sessions;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// "Can I start now?" (F08): runs the same checks as <see cref="AttemptStarter"/> without changing anything and
/// lists every failing one. The access code is only reported as required, never checked here.
/// </summary>
internal sealed class EligibilityChecker(ApecShieldDbContext db, NetworkGuard networks, TermsResolver terms, ExamClock clock)
{
    public async Task<Result<EligibilityDto>> CheckAsync(Guid testId, ExamCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var test = await db.Tests.AsNoTracking().SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);
        if (test is null || test.Status == TestStatus.Draft
            || !await db.ModuleStudents.AnyAsync(ms => ms.ModuleId == test.ModuleId && ms.StudentId == caller.StudentId, cancellationToken))
        {
            return ExamErrors.NotAssigned;
        }

        var now = clock.Now;
        var studentTerms = await terms.ResolveAsync(test, caller.StudentId, cancellationToken);
        var personalUntil = await db.TestStudentOverrides.AsNoTracking()
            .Where(o => o.TestId == test.Id && o.StudentId == caller.StudentId)
            .Select(o => o.AvailableUntil)
            .FirstOrDefaultAsync(cancellationToken);
        var attempts = await db.Attempts.AsNoTracking()
            .Where(a => a.TestId == test.Id && a.StudentId == caller.StudentId)
            .Select(a => new { a.Id, a.Status })
            .ToListAsync(cancellationToken);
        var active = attempts.Find(a => a.Status.IsActive());
        var failures = new List<string>();
        if (!await networks.AllowsAsync(test.Id, caller.Address, cancellationToken))
        {
            failures.Add(ExamErrors.NetworkNotAllowed.Code);
        }

        if (active is null)
        {
            if (StartRules.Check(test, studentTerms, attempts.Select(a => a.Status), now, personalUntil) is { } rule)
            {
                failures.Add(rule.Code);
            }

            var seat = await SessionSeats.FindAsync(db, test.Id, caller.StudentId, cancellationToken);
            if (AttemptStarter.CheckSession(test, seat) is { } session)
            {
                failures.Add(session.Code);
            }
        }

        return new EligibilityDto(failures.Count == 0, failures, test.Kind, test.AccessCodeHash is not null && active is null,
            test.RequireSession, studentTerms.AvailableFrom, studentTerms.WindowEnd(personalUntil), studentTerms.DurationMinutes,
            StartRules.AttemptsLeft(test, studentTerms, attempts.Select(a => a.Status)), active?.Id);
    }
}
