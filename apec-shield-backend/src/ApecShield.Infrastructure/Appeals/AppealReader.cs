using ApecShield.Application.Features.Appeals;
using ApecShield.Domain.Appeals;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Appeals;

/// <summary>Appeal lists for teachers, with the student's name and the question's position in the attempt.</summary>
internal sealed class AppealReader(ApecShieldDbContext db)
{
    public async Task<IReadOnlyList<AppealDto>> ListAsync(Guid testId, AppealStatus? status, CancellationToken cancellationToken)
    {
        var appeals = db.Appeals.AsNoTracking().Where(a => a.TestId == testId);
        if (status is { } wanted)
        {
            appeals = appeals.Where(a => a.Status == wanted);
        }

        return await (from a in appeals
                      join s in db.Users on a.StudentId equals s.Id
                      orderby a.Status, a.CreatedAt
                      select new AppealDto(
                          a.Id, a.AttemptId, a.TestId, a.QuestionId,
                          db.AttemptQuestions.Where(q => q.AttemptId == a.AttemptId && q.QuestionId == a.QuestionId)
                              .Select(q => (int?)q.Position).FirstOrDefault(),
                          s.Id, s.FullName, a.Text, a.Status, a.Reply,
                          db.Users.Where(u => u.Id == a.ResolvedBy).Select(u => u.FullName).FirstOrDefault(),
                          a.ResolvedAt, a.PointsBefore, a.PointsAfter, a.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public static StudentAppealDto ToStudentDto(Appeal appeal)
    {
        ArgumentNullException.ThrowIfNull(appeal);
        return new StudentAppealDto(appeal.Id, appeal.QuestionId, appeal.Text, appeal.Status, appeal.Reply, appeal.CreatedAt,
            appeal.ResolvedAt, appeal.PointsBefore, appeal.PointsAfter);
    }
}
