using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Server-side time per question (spec §6.3.7): serving a question closes the open
/// <see cref="QuestionVisit"/> and opens a new one; every closed visit adds its duration to
/// <c>AttemptQuestion.TotalTimeMs</c>, so the total always equals the sum of the visits.
/// </summary>
internal sealed class AttemptTimingService(ApecShieldDbContext db)
{
    public Task<QuestionVisit?> FindOpenVisitAsync(Guid attemptId, CancellationToken cancellationToken) =>
        db.QuestionVisits
            .Where(v => v.AttemptId == attemptId && v.LeftAt == null)
            .OrderByDescending(v => v.EnteredAt)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>Moves the student to <paramref name="target"/>: closes open visits, opens one for the target.</summary>
    public async Task EnterAsync(Attempt attempt, AttemptQuestion target, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(target);
        await CloseAsync(attempt, now, cancellationToken);
        db.QuestionVisits.Add(QuestionVisit.Enter(attempt.Id, target.QuestionId, now));
        target.MarkViewed(now);
    }

    /// <summary>Closes every open visit of the attempt (normally at most one).</summary>
    public async Task CloseAsync(Attempt attempt, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var open = await db.QuestionVisits
            .Where(v => v.AttemptId == attempt.Id && v.LeftAt == null)
            .ToListAsync(cancellationToken);
        foreach (var visit in open)
        {
            var duration = visit.Leave(now);
            attempt.Questions.FirstOrDefault(q => q.QuestionId == visit.QuestionId)?.AddTime(duration);
        }
    }
}
