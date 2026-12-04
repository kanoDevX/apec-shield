using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Sessions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>
/// Joining a classroom session by its room PIN (F07). Only sessions of tests the student is assigned to are
/// candidates; the PIN is rate-limited per student (5/min, 5-minute lock after 10 failures) and failures are
/// audited (without the PIN).
/// </summary>
internal sealed class StudentSessionService(
    ApecShieldDbContext db,
    SessionPins pins,
    PinThrottle throttle,
    SessionViews views,
    ExamUnitOfWork unitOfWork,
    ExamPushes pushes,
    IAuditLogger audit,
    ExamClock clock) : IStudentSessionService
{
    private const string Entity = "ExamSession";

    public Task<Result<StudentSessionDto>> JoinAsync(Guid studentId, JoinSessionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!throttle.TryEnter(studentId))
        {
            return Task.FromResult<Result<StudentSessionDto>>(SessionErrors.PinAttempts);
        }

        return unitOfWork.RunAsync<Result<StudentSessionDto>>(async ct =>
        {
            var candidates = await (
                    from s in db.ExamSessions
                    join t in db.Tests on s.TestId equals t.Id
                    where s.Status != ExamSessionStatus.Closed && t.Status == TestStatus.Published
                        && db.ModuleStudents.Any(ms => ms.ModuleId == t.ModuleId && ms.StudentId == studentId)
                    select s)
                .ToListAsync(ct);
            var session = candidates.Find(s => pins.Matches(s, request.Pin));
            if (session is null)
            {
                throttle.Failed(studentId);
                audit.Add(AuditActions.SessionPinFailed, Entity, studentId.ToString(), actorId: studentId);
                return SessionErrors.PinInvalid;
            }

            throttle.Succeeded(studentId);
            var participant = await db.ExamSessionParticipants
                .SingleOrDefaultAsync(p => p.SessionId == session.Id && p.StudentId == studentId, ct);
            if (participant is not null)
            {
                return participant.IsKicked ? SessionErrors.Kicked : await views.StudentAsync(session, participant, ct);
            }

            if (!session.AcceptsJoins(clock.Now))
            {
                return SessionErrors.JoinClosed;
            }

            participant = ExamSessionParticipant.Join(session, studentId, clock.Now);
            db.ExamSessionParticipants.Add(participant);
            audit.Add(AuditActions.SessionJoined, Entity, session.Id.ToString(), new { session.TestId }, studentId);
            var name = await db.Users.AsNoTracking().Where(u => u.Id == studentId).Select(u => u.FullName).SingleAsync(ct);
            pushes.LobbyChanged(session.TestId, new LobbyChangedMessage(session.Id, studentId, name, Joined: true));
            return await views.StudentAsync(session, participant, ct);
        }, cancellationToken);
    }

    public async Task<Result<StudentSessionDto>> GetAsync(Guid studentId, Guid sessionId, CancellationToken cancellationToken)
    {
        var participant = await db.ExamSessionParticipants.AsNoTracking()
            .SingleOrDefaultAsync(p => p.SessionId == sessionId && p.StudentId == studentId, cancellationToken);
        var session = participant is null
            ? null
            : await db.ExamSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        if (participant is null || session is null)
        {
            return SessionErrors.NotFound;
        }

        return participant.IsKicked ? SessionErrors.Kicked : await views.StudentAsync(session, participant, cancellationToken);
    }

    public Task<bool> IsParticipantAsync(Guid studentId, Guid sessionId, CancellationToken cancellationToken) =>
        db.ExamSessionParticipants.AnyAsync(p => p.SessionId == sessionId && p.StudentId == studentId && p.KickedAt == null,
            cancellationToken);
}
