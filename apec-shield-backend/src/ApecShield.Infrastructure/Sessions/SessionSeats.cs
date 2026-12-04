using ApecShield.Domain.Sessions;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>Finds the session a student sits in for a test (F07).</summary>
internal static class SessionSeats
{
    /// <summary>The student's seat in a session of this test that is not closed (running first), not kicked.</summary>
    public static async Task<SessionSeat?> FindAsync(ApecShieldDbContext db, Guid testId, Guid studentId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var seats = await (
                from p in db.ExamSessionParticipants
                join s in db.ExamSessions on p.SessionId equals s.Id
                where p.TestId == testId && p.StudentId == studentId && p.KickedAt == null && s.Status != ExamSessionStatus.Closed
                select new SessionSeat(s, p))
            .ToListAsync(cancellationToken);
        return seats.OrderByDescending(s => s.Session.Status == ExamSessionStatus.Running).FirstOrDefault();
    }
}
