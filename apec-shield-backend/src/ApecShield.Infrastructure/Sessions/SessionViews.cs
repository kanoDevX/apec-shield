using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Sessions;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>Builds the teacher's and the student's views of a classroom session.</summary>
internal sealed class SessionViews(ApecShieldDbContext db)
{
    public async Task<ExamSessionDto> TeacherAsync(ExamSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        var participants = await (
                from p in db.ExamSessionParticipants.AsNoTracking()
                join u in db.Users on p.StudentId equals u.Id
                where p.SessionId == session.Id
                orderby u.FullName
                select new SessionParticipantDto(p.StudentId, u.FullName, u.UserName!, p.JoinedAt, p.KickedAt != null, p.AttemptId,
                    db.Attempts.Where(a => a.Id == p.AttemptId).Select(a => (Domain.Attempts.AttemptStatus?)a.Status).FirstOrDefault()))
            .ToListAsync(cancellationToken);
        return new ExamSessionDto(session.Id, session.TestId, session.Room, session.Status, session.IsPaused,
            session.LateJoinCutoffMinutes, session.LateJoinTimeMode, session.StartedAt, session.ClosedAt, session.CreatedAt, participants);
    }

    public async Task<StudentSessionDto> StudentAsync(ExamSession session, ExamSessionParticipant participant,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(participant);
        var title = await db.Tests.AsNoTracking().Where(t => t.Id == session.TestId).Select(t => t.Title).SingleAsync(cancellationToken);
        return new StudentSessionDto(session.Id, session.TestId, title, session.Room, session.Status, session.IsPaused,
            session.StartedAt, participant.AttemptId);
    }
}
