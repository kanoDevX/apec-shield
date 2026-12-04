using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Sessions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Results;
using ApecShield.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>
/// "Start for everyone" (F07): one attempt per lobby participant without an active attempt, all with the session's
/// start time, each under the same application lock a student's own start takes. The attempts wait for their
/// student (<see cref="Attempt.AwaitingEntry"/>): the student's start call receives the session token. Participants
/// the rules refuse (no attempts left, closed window) are skipped with the reason.
/// </summary>
internal sealed class SessionStarter(
    ApecShieldDbContext db,
    TermsResolver terms,
    SessionViews views,
    ExamPushes pushes,
    IAuditLogger audit,
    ExamClock clock)
{
    public async Task<Result<SessionStartResultDto>> StartAsync(ExamSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var test = await db.Tests.AsNoTracking()
            .Include(t => t.Questions).ThenInclude(q => q.Options)
            .Include(t => t.DrawRules)
            .AsSplitQuery()
            .SingleAsync(t => t.Id == session.TestId, cancellationToken);
        if (test.Status != TestStatus.Published)
        {
            return SessionErrors.TestNotPublished;
        }

        var now = clock.Now;
        session.Start(now);
        var participants = await db.ExamSessionParticipants
            .Where(p => p.SessionId == session.Id && p.KickedAt == null && p.AttemptId == null)
            .ToListAsync(cancellationToken);
        var started = new List<Attempt>();
        var skipped = new List<SessionSkipDto>();
        foreach (var participant in participants)
        {
            var outcome = await StartOneAsync(test, session, participant, now, cancellationToken);
            if (outcome.IsSuccess)
            {
                started.Add(outcome.Value);
            }
            else
            {
                skipped.Add(new SessionSkipDto(participant.StudentId, outcome.Error.Code));
            }
        }

        audit.Add(AuditActions.SessionStarted, "ExamSession", session.Id.ToString(),
            new { session.TestId, started = started.Count, skipped = skipped.Count });
        await db.SaveChangesAsync(cancellationToken);
        await PushAsync(session, started, now, cancellationToken);
        return new SessionStartResultDto(await views.TeacherAsync(session, cancellationToken), started.Count, skipped);
    }

    private async Task<Result<Attempt>> StartOneAsync(Test test, ExamSession session, ExamSessionParticipant participant,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var studentId = participant.StudentId;
        await ExamTransactions.AppLockAsync(db, $"exam-start:{test.Id:N}:{studentId:N}", cancellationToken);
        var attempts = await db.Attempts.AsNoTracking().Where(a => a.TestId == test.Id && a.StudentId == studentId)
            .Select(a => new { a.Status, a.AttemptNumber }).ToListAsync(cancellationToken);
        if (attempts.Exists(a => a.Status.IsActive()))
        {
            return ExamErrors.AttemptAlreadyActive;
        }

        var personal = await db.TestStudentOverrides
            .SingleOrDefaultAsync(o => o.TestId == test.Id && o.StudentId == studentId, cancellationToken);
        var studentTerms = await terms.ResolveAsync(test, studentId, cancellationToken);
        if (StartRules.Check(test, studentTerms, attempts.Select(a => a.Status), now, personal?.AvailableUntil) is { } error)
        {
            return error;
        }

        var deadline = studentTerms.DeadlineFor(now, personal?.ConsumeExtraMinutes() ?? 0, personal?.AvailableUntil);
        if (deadline <= now)
        {
            return ExamErrors.TestNotAvailable;
        }

        var number = attempts.Count == 0 ? 1 : attempts.Max(a => a.AttemptNumber) + 1;
        var attempt = Attempt.Start(new AttemptStart(test.Id, studentId, number, now, deadline,
            TokenHashing.Sha256Hex(TokenHashing.NewToken()), AttemptPlanner.Plan(test), IpHash: null, UserAgent: null,
            ExamSessionId: session.Id, AwaitingEntry: true, TimeMultiplier: studentTerms.TimeMultiplier,
            AccommodationMinutes: studentTerms.AccommodationMinutes, HasOverride: studentTerms.HasOverride));
        db.Attempts.Add(attempt);
        participant.LinkAttempt(attempt.Id);
        return attempt;
    }

    private async Task PushAsync(ExamSession session, List<Attempt> started, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ids = started.Select(a => a.StudentId).ToList();
        var students = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.FullName, UserName: u.UserName ?? string.Empty), cancellationToken);
        foreach (var attempt in started)
        {
            var (name, userName) = students[attempt.StudentId];
            pushes.MonitorChanged(attempt.TestId, LiveRows.From(attempt, name, userName, now, online: false));
        }

        pushes.SessionChanged(session);
    }
}
