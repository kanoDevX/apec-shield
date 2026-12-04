using System.Text.Json;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Tests;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Configurations;
using ApecShield.Infrastructure.Results;
using ApecShield.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Start / resume (spec §6.3.1–2). Runs inside the caller's transaction under an exclusive application
/// lock on test + student, so concurrent starts are serialised; the filtered unique index "one active
/// attempt per student and test" is the last line of defence.
/// </summary>
internal sealed class AttemptStarter(
    ApecShieldDbContext db,
    IViolationPolicy policy,
    IAccessCodeHasher accessCodes,
    AccessCodeThrottle throttle,
    IAuditLogger audit,
    ExamPushes pushes,
    ExamClock clock)
{
    public async Task<Result<AttemptStarted>> StartAsync(Guid testId, StartAttemptRequest request, ExamCaller caller,
        CancellationToken cancellationToken)
    {
        var test = await db.Tests.AsNoTracking()
            .Include(t => t.Questions).ThenInclude(q => q.Options)
            .Include(t => t.DrawRules)
            .AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);
        if (test is null || test.Status == TestStatus.Draft || !await IsAssignedAsync(test.ModuleId, caller.StudentId, cancellationToken))
        {
            return ExamErrors.NotAssigned;
        }

        await ExamTransactions.AppLockAsync(db, $"exam-start:{testId:N}:{caller.StudentId:N}", cancellationToken);
        var attempts = await db.Attempts.Include(a => a.Questions)
            .Where(a => a.TestId == testId && a.StudentId == caller.StudentId)
            .ToListAsync(cancellationToken);
        var now = clock.Now;
        var active = attempts.Find(a => a.Status.IsActive());
        return active is null
            ? await CreateAsync(test, attempts, request, caller, now, cancellationToken)
            : await ContinueAsync(active, test, now, cancellationToken);
    }

    private Task<bool> IsAssignedAsync(Guid moduleId, Guid studentId, CancellationToken cancellationToken) =>
        db.Modules.AnyAsync(m => m.Id == moduleId
            && db.ModuleStudents.Any(ms => ms.ModuleId == m.Id && ms.StudentId == studentId), cancellationToken);

    private async Task<Result<AttemptStarted>> ContinueAsync(Attempt active, Test test, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (active.Status == AttemptStatus.ResumeAllowed)
        {
            var token = TokenHashing.NewToken();
            active.Resume(now, TokenHashing.Sha256Hex(token));
            audit.Add(AuditActions.AttemptResumed, "Attempt", active.Id.ToString(), new { active.TestId, active.DeadlineAt },
                active.StudentId);
            return await StartedAsync(active, test, token, resumed: true, cancellationToken);
        }

        // A second start while the attempt runs is a second tab or device — unless it is a double submit
        // of the same start (both requests arrive within a few seconds; the first one got the cookie).
        var duplicateWindow = TimeSpan.FromSeconds(clock.Options.DuplicateStartWindowSeconds);
        if (active.Status == AttemptStatus.InProgress && now - active.StartedAt >= duplicateWindow)
        {
            await policy.ApplyAsync(active, test.AntiCheat,
                new ViolationReport(ViolationType.MultipleSessions, DetailsJson: JsonSerializer.Serialize(new { source = "start" })),
                cancellationToken);
        }

        return ExamErrors.AttemptAlreadyActive;
    }

    private async Task<Result<AttemptStarted>> CreateAsync(Test test, List<Attempt> attempts, StartAttemptRequest request,
        ExamCaller caller, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var personal = await db.TestStudentOverrides
            .SingleOrDefaultAsync(o => o.TestId == test.Id && o.StudentId == caller.StudentId, cancellationToken);
        if (CheckRules(test, attempts, request, caller, now, personal?.AvailableUntil) is { } error)
        {
            return error;
        }

        var token = TokenHashing.NewToken();
        var number = attempts.Count == 0 ? 1 : attempts.Max(a => a.AttemptNumber) + 1;
        var extraMinutes = personal?.ConsumeExtraMinutes() ?? 0;
        var deadline = test.DeadlineFor(now, extraMinutes, personal?.AvailableUntil);
        var attempt = Attempt.Start(new AttemptStart(test.Id, caller.StudentId, number, now, deadline,
            TokenHashing.Sha256Hex(token), AttemptPlanner.Plan(test), caller.IpHash, caller.UserAgent));
        db.Attempts.Add(attempt);
        audit.Add(AuditActions.AttemptStarted, "Attempt", attempt.Id.ToString(),
            new { attempt.TestId, attempt.AttemptNumber, request.ClientInfo }, caller.StudentId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, AttemptConfiguration.OneActiveAttemptIndex))
        {
            db.ChangeTracker.Clear();
            return ExamErrors.AttemptAlreadyActive;
        }

        return await StartedAsync(attempt, test, token, resumed: false, cancellationToken);
    }

    private Error? CheckRules(Test test, List<Attempt> attempts, StartAttemptRequest request, ExamCaller caller,
        DateTimeOffset now, DateTimeOffset? personalUntil)
    {
        if (!test.IsOpenAt(now, personalUntil))
        {
            return ExamErrors.TestNotAvailable;
        }

        if (attempts.Count(a => a.Status != AttemptStatus.Voided) >= test.MaxAttempts)
        {
            return ExamErrors.NoAttemptsLeft;
        }

        if (test.AntiCheat.BlockExtendedDisplay && request.ClientInfo?.ExtendedDisplay == true)
        {
            return ExamErrors.ExtendedDisplayBlocked;
        }

        if (test.AccessCodeHash is null)
        {
            return null;
        }

        if (throttle.IsBlocked(caller.StudentId, test.Id))
        {
            return ExamErrors.AccessCodeAttempts;
        }

        if (!accessCodes.Verify(test.AccessCodeHash, request.AccessCode))
        {
            throttle.RecordFailure(caller.StudentId, test.Id);
            return ExamErrors.AccessCodeInvalid;
        }

        return null;
    }

    private async Task<AttemptStarted> StartedAsync(Attempt attempt, Test test, string token, bool resumed,
        CancellationToken cancellationToken)
    {
        var student = await db.Users.AsNoTracking()
            .Where(u => u.Id == attempt.StudentId)
            .Select(u => new { u.FullName, u.UserName })
            .SingleAsync(cancellationToken);
        var session = new AttemptSessionDto(
            attempt.Id,
            attempt.DeadlineAt,
            clock.Now,
            attempt.Questions.Count,
            test.NavigationMode,
            ExamRules.ToDto(test.AntiCheat, clock.Options.HeartbeatIntervalSeconds),
            test.Language,
            $"{student.FullName} · {student.UserName}",
            resumed);
        pushes.MonitorChanged(attempt.TestId, LiveRows.From(attempt, student.FullName, student.UserName ?? string.Empty, clock.Now, online: false));
        return new AttemptStarted(session, new ExamSessionTicket($"{attempt.Id:N}.{token}", attempt.DeadlineAt.AddMinutes(5)));
    }
}
