using ApecShield.Application.Features.Grading;
using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Grades a finished attempt: per-question points from <see cref="IGradingService"/>, totals over the
/// questions of this attempt (a pool subset has its own maximum). Points a teacher set are kept as they
/// are (also by a regrade). Answered essays without a teacher's points leave the attempt
/// <c>PendingManual</c>; unanswered questions score 0. Once nothing is pending and a teacher graded
/// something, the attempt is <c>Graded</c>.
/// </summary>
internal sealed class AttemptGrader(AttemptQuestionSource source, IGradingService grading)
{
    public async Task GradeAsync(Attempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var questions = await source.LoadAsync(attempt, cancellationToken);
        decimal score = 0;
        decimal max = 0;
        var pendingManual = false;
        var manual = false;
        foreach (var item in attempt.Questions)
        {
            if (!questions.TryGetValue(item.QuestionId, out var question))
            {
                continue;
            }

            max += question.Points;
            if (item.ManuallyGraded)
            {
                manual = true;
                score += Math.Min(item.PointsAwarded ?? 0, question.Points);
                continue;
            }

            var grade = grading.Grade(question, item.Answer, item.ExpectedValue);
            if (grade.PendingManual && item.Answer is not null)
            {
                pendingManual = true;
                continue;
            }

            item.ApplyAutoGrade(grade.IsCorrect, grade.Points);
            score += grade.Points;
        }

        attempt.ApplyGrade(Math.Min(score, max), max, pendingManual);
        if (manual && !pendingManual)
        {
            attempt.MarkManuallyGraded();
        }
    }
}
