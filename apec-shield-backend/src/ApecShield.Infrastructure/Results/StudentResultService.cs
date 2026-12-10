using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.StudentResults;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// The student's view of a finished attempt. Correct answers are revealed only with
/// <c>ScoreAndReview</c> and only when nobody can still be writing the test: it is closed or past its
/// window (including every personal extension) and no attempt of it is still active.
/// </summary>
internal sealed class StudentResultService(ApecShieldDbContext db, AttemptQuestionSource source, ReviewWindow reviewWindow)
    : IStudentResultService
{
    public async Task<Result<StudentResultDto>> GetAsync(Guid studentId, Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await db.Attempts.AsNoTracking().Include(a => a.Questions)
            .SingleOrDefaultAsync(a => a.Id == attemptId && a.StudentId == studentId, cancellationToken);
        if (attempt is null)
        {
            return ExamErrors.AttemptNotFound;
        }

        var test = await db.Tests.AsNoTracking().IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .SingleAsync(t => t.Id == attempt.TestId, cancellationToken);
        var statusOnly = StatusOnly(attempt, test);
        if (!attempt.Status.IsFinished() || attempt.Status.IsTerminated() || test.ResultVisibility == ResultVisibility.Hidden)
        {
            return statusOnly;
        }

        var pending = attempt.GradingStatus == GradingStatus.PendingManual;
        if (pending)
        {
            return statusOnly with { GradingPending = true };
        }

        bool? passed = attempt.Percent is { } percent ? percent >= test.PassingPercent : null;
        var scored = statusOnly with
        {
            Score = attempt.Score,
            MaxScore = attempt.MaxScore,
            Percent = attempt.Percent,
            Passed = passed,
        };
        if (test.ResultVisibility != ResultVisibility.ScoreAndReview
            || !await reviewWindow.IsOpenAsync(test, cancellationToken))
        {
            return scored;
        }

        var questions = await source.LoadAsync(attempt, cancellationToken);
        var review = attempt.Questions.Where(q => questions.ContainsKey(q.QuestionId))
            .OrderBy(q => q.Position)
            .Select(q => Review(q, questions[q.QuestionId], test.Language))
            .ToList();
        var ended = attempt.EndedAt ?? attempt.SubmittedAt ?? attempt.StartedAt;
        DateTimeOffset? appealClosesAt = test.AppealWindowDays > 0
            ? AppealWindow.ClosesAt(ended, test.AvailableUntil, test.AppealWindowDays)
            : null;
        return scored with { ReviewAvailable = true, Review = review, AppealClosesAt = appealClosesAt };
    }

    private static StudentResultDto StatusOnly(Attempt attempt, Test test) =>
        new(attempt.Id, test.Id, test.Title, attempt.AttemptNumber, attempt.Status, test.ResultVisibility, attempt.EndedAt,
            MessageFor(attempt.Status), GradingPending: false, Score: null, MaxScore: null, Percent: null, Passed: null,
            ReviewAvailable: false, Review: null);

    private static string? MessageFor(AttemptStatus status) => status switch
    {
        AttemptStatus.TerminatedViolation => StudentResultCodes.TerminatedViolation,
        AttemptStatus.TerminatedConnectionLost => StudentResultCodes.ConnectionLost,
        AttemptStatus.TerminatedByTeacher => StudentResultCodes.EndedByTeacher,
        AttemptStatus.Voided => StudentResultCodes.Voided,
        AttemptStatus.InProgress or AttemptStatus.Paused or AttemptStatus.ResumeAllowed => StudentResultCodes.NotFinished,
        _ => null,
    };

    private static ReviewQuestionDto Review(AttemptQuestion slot, Question question, ContentLanguage language) =>
        new(
            slot.Position,
            question.Type,
            StudentQuestionPresenter.TextFor(slot, question, language),
            question.Points,
            slot.PointsAwarded,
            slot.IsCorrect,
            slot.Answer,
            question.AnswerKey is EssayKey or CalculatedKey ? null : question.AnswerKey,
            question.Options.OrderBy(o => o.OrderIndex).Select(o => new ReviewOptionDto(o.Id, o.Text, o.IsCorrect)).ToList(),
            question.Explanation,
            slot.TeacherComment,
            question.AnswerKey is CalculatedKey key && slot.ExpectedValue is { } expected
                ? CalculatedText.FormatAnswer(expected, key.AnswerDecimals, language)
                : null,
            slot.QuestionId);
}
