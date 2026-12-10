using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Sessions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>
/// The teacher's classroom sessions. Every change runs in one exam unit of work (pushes after the commit).
/// Pause and resume act on every attempt of the session under the attempts' row locks.
/// </summary>
internal sealed class ExamSessionService(
    ApecShieldDbContext db,
    OwnedContent owned,
    SessionPins pins,
    SessionStarter starter,
    SessionViews views,
    ExamUnitOfWork unitOfWork,
    ExamPushes pushes,
    IAuditLogger audit,
    ExamClock clock) : IExamSessionService
{
    private const string Entity = "ExamSession";

    public Task<Result<ExamSessionDto>> CreateAsync(Guid testId, CreateExamSessionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return unitOfWork.RunAsync<Result<ExamSessionDto>>(async ct =>
        {
            var test = await owned.Tests(includeArchived: false).SingleOrDefaultAsync(t => t.Id == testId, ct);
            if (test is null)
            {
                return Error.NotFound(TestService.NotFoundCode);
            }

            if (test.IsPractice)
            {
                return SessionErrors.NotForPractice;
            }

            if (test.Status != TestStatus.Published)
            {
                return SessionErrors.TestNotPublished;
            }

            var session = ExamSession.Create(test.Id, owned.TeacherId, request.Room, request.LateJoinCutoffMinutes,
                request.LateJoinTimeMode, pins.NewProtectedSecret());
            db.ExamSessions.Add(session);
            test.SetRequireSession(request.RequireSession);
            audit.Add(AuditActions.SessionCreated, Entity, session.Id.ToString(),
                new { session.TestId, session.Room, session.LateJoinCutoffMinutes, session.LateJoinTimeMode, request.RequireSession });
            await db.SaveChangesAsync(ct);
            return await views.TeacherAsync(session, ct);
        }, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<ExamSessionDto>>> ListAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (!await owned.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var sessions = await db.ExamSessions.AsNoTracking().Where(s => s.TestId == testId)
            .OrderByDescending(s => s.CreatedAt).ToListAsync(cancellationToken);
        var list = new List<ExamSessionDto>(sessions.Count);
        foreach (var session in sessions)
        {
            list.Add(await views.TeacherAsync(session, cancellationToken));
        }

        return list;
    }

    public async Task<Result<ExamSessionDto>> GetAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await FindAsync(testId, sessionId, cancellationToken);
        return session is null ? SessionErrors.NotFound : await views.TeacherAsync(session, cancellationToken);
    }

    public async Task<Result<SessionPinDto>> PinAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await FindAsync(testId, sessionId, cancellationToken);
        if (session is null)
        {
            return SessionErrors.NotFound;
        }

        if (session.Status == ExamSessionStatus.Closed)
        {
            return SessionErrors.JoinClosed;
        }

        var (pin, validUntil) = pins.Current(session);
        return new SessionPinDto(pin, validUntil, SessionPins.StepSeconds);
    }

    public Task<Result<SessionStartResultDto>> StartAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync<Result<SessionStartResultDto>>(async ct =>
        {
            var session = await FindAsync(testId, sessionId, ct);
            return session is null ? SessionErrors.NotFound : await starter.StartAsync(session, ct);
        }, cancellationToken);

    public const int MaxPauseReasonLength = 200;
    public const string PauseReasonTooLongCode = "PAUSE_REASON_TOO_LONG";

    public Task<Result<ExamSessionDto>> PauseAsync(Guid testId, Guid sessionId, string? reason, CancellationToken cancellationToken)
    {
        var note = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (note is { Length: > MaxPauseReasonLength })
        {
            return Task.FromResult<Result<ExamSessionDto>>(Error.Validation(PauseReasonTooLongCode,
                [new FieldError("reason", PauseReasonTooLongCode)]));
        }

        return ChangeAsync(testId, sessionId, paused: true, note, cancellationToken);
    }

    public Task<Result<ExamSessionDto>> ResumeAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken) =>
        ChangeAsync(testId, sessionId, paused: false, reason: null, cancellationToken);

    public Task<Result<ExamSessionDto>> CloseAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync<Result<ExamSessionDto>>(async ct =>
        {
            var session = await FindAsync(testId, sessionId, ct, tracked: true);
            if (session is null)
            {
                return SessionErrors.NotFound;
            }

            session.Close(clock.Now);
            audit.Add(AuditActions.SessionClosed, Entity, session.Id.ToString(), new { session.TestId });
            pushes.SessionChanged(session);
            return await views.TeacherAsync(session, ct);
        }, cancellationToken);

    public Task<Result<ExamSessionDto>> KickAsync(Guid testId, Guid sessionId, Guid studentId, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync<Result<ExamSessionDto>>(async ct =>
        {
            var session = await FindAsync(testId, sessionId, ct);
            var participant = session is null
                ? null
                : await db.ExamSessionParticipants.SingleOrDefaultAsync(p => p.SessionId == sessionId && p.StudentId == studentId, ct);
            if (session is null || participant is null)
            {
                return SessionErrors.NotFound;
            }

            if (!participant.IsKicked)
            {
                participant.Kick(clock.Now);
                audit.Add(AuditActions.SessionParticipantKicked, Entity, session.Id.ToString(), new { session.TestId, studentId });
                var name = await db.Users.AsNoTracking().Where(u => u.Id == studentId).Select(u => u.FullName).SingleAsync(ct);
                pushes.Kicked(session.Id, studentId);
                pushes.LobbyChanged(session.TestId, new Application.Features.Monitoring.LobbyChangedMessage(session.Id, studentId, name, Joined: false));
                await db.SaveChangesAsync(ct);
            }

            return await views.TeacherAsync(session, ct);
        }, cancellationToken);

    private Task<Result<ExamSessionDto>> ChangeAsync(Guid testId, Guid sessionId, bool paused, string? reason,
        CancellationToken cancellationToken) =>
        unitOfWork.RunAsync<Result<ExamSessionDto>>(async ct =>
        {
            var session = await FindAsync(testId, sessionId, ct, tracked: true);
            if (session is null)
            {
                return SessionErrors.NotFound;
            }

            var now = clock.Now;
            if (paused)
            {
                session.Pause(now);
            }
            else
            {
                session.Resume();
            }

            await db.Database.SqlQuery<Guid>(
                    $"SELECT [Id] AS [Value] FROM [dbo].[Attempts] WITH (UPDLOCK, ROWLOCK) WHERE [ExamSessionId] = {sessionId}")
                .ToListAsync(ct);
            var from = paused ? AttemptStatus.InProgress : AttemptStatus.Paused;
            var attempts = await db.Attempts.Where(a => a.ExamSessionId == sessionId && a.Status == from).ToListAsync(ct);
            foreach (var attempt in attempts)
            {
                if (paused)
                {
                    attempt.Pause(now);
                }
                else
                {
                    attempt.Unpause(now);
                }

                audit.Add(paused ? AuditActions.AttemptPaused : AuditActions.AttemptUnpaused, "Attempt", attempt.Id.ToString(),
                    new { session.Id, attempt.DeadlineAt });
                pushes.SessionPaused(attempt, now, reason);
            }

            audit.Add(paused ? AuditActions.SessionPaused : AuditActions.SessionResumed, Entity, session.Id.ToString(),
                new { session.TestId, attempts = attempts.Count, reason });
            pushes.SessionChanged(session);
            await db.SaveChangesAsync(ct);
            return await views.TeacherAsync(session, ct);
        }, cancellationToken);

    /// <summary>A session of one of the caller's tests; foreign ids look missing.</summary>
    private async Task<ExamSession?> FindAsync(Guid testId, Guid sessionId, CancellationToken cancellationToken, bool tracked = true)
    {
        if (!await owned.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return null;
        }

        var sessions = tracked ? db.ExamSessions : db.ExamSessions.AsNoTracking();
        return await sessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.TestId == testId, cancellationToken);
    }
}
