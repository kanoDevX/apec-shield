using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Results;

namespace ApecShield.Infrastructure.Appeals;

/// <summary>Sets the points of one question of a finished attempt and regrades it, under the attempt's row lock.</summary>
internal sealed class AppealRegrader(
    OwnedAttempts owned,
    AttemptQuestionSource source,
    AttemptGrader grader,
    ExamUnitOfWork unitOfWork)
{
    /// <summary>
    /// <paramref name="points"/> <c>null</c> gives the question's full points. Returns the points before and after, or an error.
    /// </summary>
    public Task<Result<(decimal? Before, decimal After, bool ScoreChanged)>> SetPointsAsync(Guid attemptId, Guid questionId, decimal? points,
        string? comment, CancellationToken cancellationToken) =>
        unitOfWork.LockedAsync(attemptId, ct => ApplyAsync(attemptId, questionId, points, comment, ct), cancellationToken);

    /// <summary>
    /// The change itself, for a caller that already holds the attempt's lock inside <see cref="ExamUnitOfWork"/> (the unit
    /// of work clears the change tracker when it starts, so anything else to save must be loaded inside it as well).
    /// </summary>
    public async Task<Result<(decimal? Before, decimal After, bool ScoreChanged)>> ApplyAsync(Guid attemptId, Guid questionId, decimal? points,
        string? comment, CancellationToken ct)
    {
        var attempt = await owned.FindAsync(attemptId, ct);
        if (attempt is null)
        {
            return ResultsErrors.AttemptNotFound;
        }

        if (!attempt.Status.IsFinished())
        {
            return ResultsErrors.AttemptNotFinished;
        }

        var questions = await source.LoadAsync(attempt, ct);
        var slot = attempt.Questions.FirstOrDefault(q => q.QuestionId == questionId);
        if (slot is null || !questions.TryGetValue(questionId, out var question))
        {
            return ResultsErrors.GradeQuestionUnknown;
        }

        var awarded = points ?? question.Points;
        if (awarded > question.Points)
        {
            return ResultsErrors.GradePointsInvalid;
        }

        var before = slot.PointsAwarded;
        var scoreBefore = attempt.Score;
        slot.ApplyManualGrade(awarded, question.Points, string.IsNullOrWhiteSpace(comment) ? slot.TeacherComment : comment.Trim());
        await grader.GradeAsync(attempt, ct);
        return (before, awarded, scoreBefore != attempt.Score);
    }
}
