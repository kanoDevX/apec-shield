using ApecShield.Application.Features.Grading;
using ApecShield.Application.Features.Questions;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Integrity;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>Loads one attempt of the teacher's own test with everything the review page shows.</summary>
internal sealed class AttemptReviewReader(
    ApecShieldDbContext db,
    OwnedAttempts owned,
    AttemptQuestionSource source,
    IGradingService grading,
    ExamClock clock)
{
    public async Task<AttemptDetailDto?> LoadAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await owned.Query().AsNoTracking().Include(a => a.Questions)
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken);
        if (attempt is null)
        {
            return null;
        }

        var test = await db.Tests.AsNoTracking().IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .Where(t => t.Id == attempt.TestId)
            .Select(t => new { t.Title, t.PassingPercent, t.Language })
            .SingleAsync(cancellationToken);
        var (fullName, userName) = await owned.NameOfAsync(attempt.StudentId, cancellationToken);
        var questions = await source.LoadAsync(attempt, cancellationToken);
        var positions = attempt.Questions.ToDictionary(q => q.QuestionId, q => q.Position);

        var visits = await db.QuestionVisits.AsNoTracking()
            .Where(v => v.AttemptId == attemptId)
            .OrderBy(v => v.EnteredAt)
            .Select(v => new { v.QuestionId, v.EnteredAt, v.LeftAt, v.DurationMs })
            .ToListAsync(cancellationToken);
        var violations = await db.ViolationEvents.AsNoTracking()
            .Where(v => v.AttemptId == attemptId)
            .OrderBy(v => v.ServerTimestamp)
            .Select(v => new ViolationEventDto(v.Id, v.Type, v.ActionTaken, v.ServerTimestamp, v.ClientTimestamp, v.DurationMs, v.DetailsJson))
            .ToListAsync(cancellationToken);
        var restorations = await (
                from r in db.AccessRestorations.AsNoTracking()
                join teacher in db.Users on r.TeacherId equals teacher.Id
                where r.AttemptId == attemptId
                orderby r.CreatedAt
                select new RestorationDto(r.Id, r.Mode, r.ExtraMinutes, r.Reason, teacher.FullName, r.CreatedAt))
            .ToListAsync(cancellationToken);
        var integrity = await LatestReportAsync(attemptId, cancellationToken);

        return new AttemptDetailDto(
            attempt.Id, attempt.TestId, test.Title, attempt.StudentId, fullName, userName, attempt.AttemptNumber,
            attempt.Status, attempt.EndedReason, attempt.StartedAt, attempt.DeadlineAt, attempt.EndedAt,
            attempt.RemainingSeconds(clock.Now), attempt.Score, attempt.MaxScore, attempt.Percent,
            attempt.Percent is { } percent && attempt.Status.IsFinished() ? percent >= test.PassingPercent : null,
            attempt.GradingStatus, attempt.ViolationCount, attempt.WarningCount, attempt.CheatingSuspected, attempt.RestoreCount,
            attempt.StartUserAgent, attempt.StartIpHash,
            attempt.Questions.OrderBy(q => q.Position)
                .Select(item => Review(item, questions.GetValueOrDefault(item.QuestionId), test.Language))
                .ToList(),
            visits.ConvertAll(v => new QuestionVisitDto(positions.GetValueOrDefault(v.QuestionId), v.QuestionId, v.EnteredAt, v.LeftAt, v.DurationMs)),
            violations,
            restorations,
            integrity is null ? null : ToDto(integrity));
    }

    public Task<IntegrityReport?> LatestReportAsync(Guid attemptId, CancellationToken cancellationToken) =>
        db.IntegrityReports
            .Where(r => r.AttemptId == attemptId && r.Kind == IntegrityReportKind.Attempt)
            .OrderByDescending(r => r.GeneratedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public static IntegrityReportDto ToDto(IntegrityReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new IntegrityReportDto(report.Id, report.RiskScore, report.RiskLevel, report.SummaryText, report.SignalsJson,
            report.ModelUsed, report.GeneratedAt, report.TeacherVerdict, report.TeacherNote, report.ReviewedAt);
    }

    private AttemptQuestionReviewDto Review(AttemptQuestion item, Question? question, ContentLanguage language)
    {
        var needsManual = question is not null && item.Answer is not null && !item.ManuallyGraded
            && grading.Grade(question, item.Answer).PendingManual;
        return new AttemptQuestionReviewDto(
            item.Position,
            item.QuestionId,
            question?.Type ?? default,
            question is null ? string.Empty : StudentQuestionPresenter.TextFor(item, question, language),
            question?.Points ?? 0,
            item.PointsAwarded,
            item.IsCorrect,
            needsManual,
            item.ManuallyGraded,
            item.Answer,
            question?.AnswerKey,
            question?.Options.OrderBy(o => o.OrderIndex).Select(o => new TeacherOptionDto(o.Id, o.Text, o.IsCorrect, o.OrderIndex)).ToList()
                ?? [],
            item.TotalTimeMs,
            item.VisitCount,
            item.AnswerChangeCount,
            item.FirstViewedAt,
            item.AnsweredAt,
            item.TeacherComment,
            item.VariablesJson is null ? null : CalculatedVariant.ParseValues(item.VariablesJson),
            item.ExpectedValue);
    }
}
