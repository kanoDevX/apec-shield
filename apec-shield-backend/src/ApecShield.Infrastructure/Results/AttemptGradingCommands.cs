using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Exam;

namespace ApecShield.Infrastructure.Results;

/// <summary>Manual grading, regrading and the integrity verdict, each under the attempt's row lock.</summary>
internal sealed class AttemptGradingCommands(
    OwnedAttempts owned,
    AttemptQuestionSource source,
    AttemptGrader grader,
    AttemptReviewReader review,
    ExamUnitOfWork unitOfWork,
    IAuditLogger audit,
    ExamClock clock)
{
    public Task<Result<bool>> GradeAsync(Guid attemptId, GradeAttemptRequest request, CancellationToken cancellationToken) =>
        unitOfWork.LockedAsync<Result<bool>>(attemptId, async ct =>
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
            foreach (var item in request.Items)
            {
                var slot = attempt.Questions.FirstOrDefault(q => q.QuestionId == item.QuestionId);
                if (slot is null || !questions.TryGetValue(item.QuestionId, out var question))
                {
                    return ResultsErrors.GradeQuestionUnknown;
                }

                if (item.Points > question.Points)
                {
                    return ResultsErrors.GradePointsInvalid;
                }

                slot.ApplyManualGrade(item.Points, question.Points, string.IsNullOrWhiteSpace(item.Comment) ? null : item.Comment.Trim());
            }

            var before = attempt.Score;
            await grader.GradeAsync(attempt, ct);
            audit.Add(AuditActions.AttemptGraded, "Attempt", attempt.Id.ToString(),
                new { attempt.TestId, Questions = request.Items.Select(i => i.QuestionId).ToList(), Before = before, After = attempt.Score });
            return true;
        }, cancellationToken);

    /// <summary>Re-grades one finished attempt; returns whether its score changed.</summary>
    public Task<bool> RegradeOneAsync(Guid attemptId, CancellationToken cancellationToken) =>
        unitOfWork.LockedAsync(attemptId, async ct =>
        {
            var attempt = await owned.FindAsync(attemptId, ct);
            if (attempt is null || !attempt.Status.IsFinished())
            {
                return false;
            }

            var before = attempt.Score;
            await grader.GradeAsync(attempt, ct);
            return before != attempt.Score;
        }, cancellationToken);

    public Task AuditRegradeAsync(Guid testId, int attempts, int changed, CancellationToken cancellationToken) =>
        audit.WriteAsync(AuditActions.TestRegraded, "Test", testId.ToString(), new { attempts, changed },
            cancellationToken: cancellationToken);

    public Task<Result<IntegrityReportDto>> SetVerdictAsync(Guid attemptId, IntegrityVerdictRequest request,
        CancellationToken cancellationToken) =>
        unitOfWork.LockedAsync<Result<IntegrityReportDto>>(attemptId, async ct =>
        {
            var attempt = await owned.FindAsync(attemptId, ct);
            if (attempt is null)
            {
                return ResultsErrors.AttemptNotFound;
            }

            var report = await review.LatestReportAsync(attemptId, ct);
            if (report is null)
            {
                return ResultsErrors.IntegrityReportMissing;
            }

            report.Review(request.Verdict, clock.Now, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());
            audit.Add(AuditActions.AttemptIntegrityReviewed, "Attempt", attempt.Id.ToString(),
                new { attempt.TestId, ReportId = report.Id, Verdict = request.Verdict.ToString() });
            return AttemptReviewReader.ToDto(report);
        }, cancellationToken);
}
