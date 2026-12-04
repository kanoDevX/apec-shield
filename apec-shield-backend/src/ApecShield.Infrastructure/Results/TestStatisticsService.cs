using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Grading;
using ApecShield.Application.Features.Results;
using ApecShield.Application.Features.Statistics;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Test and module statistics over each student's latest finished attempt. Answers waiting for manual
/// grading are left out of the item analysis until graded.
/// </summary>
internal sealed class TestStatisticsService(ApecShieldDbContext db, OwnedContent owned, IGradingService grading)
    : ITestStatisticsService
{
    public async Task<Result<TestStatisticsDto>> GetTestAsync(Guid testId, bool includePractice, CancellationToken cancellationToken)
    {
        var test = await owned.TestWithQuestionsAsync(testId, cancellationToken);
        if (test is null)
        {
            return ResultsErrors.TestNotFound;
        }

        var assigned = await db.ModuleStudents.CountAsync(ms => ms.ModuleId == test.ModuleId, cancellationToken);
        var latest = await LatestAttemptsAsync([testId], includeQuestions: true, includePractice, cancellationToken);
        var finished = latest.Where(a => a.Status.IsFinished() && a.Percent is not null).ToList();
        var percents = finished.ConvertAll(a => a.Percent!.Value);
        var durations = finished.Where(a => (a.SubmittedAt ?? a.EndedAt) is not null)
            .Select(a => ((a.SubmittedAt ?? a.EndedAt)!.Value - a.StartedAt).TotalSeconds)
            .ToList();

        return new TestStatisticsDto(
            test.Id,
            test.Title,
            test.PassingPercent,
            assigned,
            latest.Count,
            finished.Count(a => !a.Status.IsTerminated()),
            finished.Count(a => a.Status.IsTerminated()),
            finished.Count(a => a.GradingStatus == GradingStatus.PendingManual),
            ScoreStatistics.Summarise(percents, test.PassingPercent),
            durations.Count == 0 ? null : (long)Math.Round(durations.Average()),
            ScoreStatistics.Histogram(percents),
            ItemsOf(test, finished).Select(q => Item(q, finished)).ToList());
    }

    /// <summary>Fixed questions, plus the pool questions of draw rules that at least one finished attempt was served.</summary>
    private static IEnumerable<Question> ItemsOf(Domain.Tests.Test test, List<Attempt> finished)
    {
        var served = finished.SelectMany(a => a.Questions).Select(q => q.QuestionId).ToHashSet();
        return test.Questions.Where(q => q.DrawRuleId is null || served.Contains(q.Id)).OrderBy(q => q.OrderIndex);
    }

    public async Task<Result<ModuleStatisticsDto>> GetModuleAsync(Guid moduleId, bool includePractice,
        CancellationToken cancellationToken)
    {
        if (!await owned.IsModuleAsync(moduleId, cancellationToken))
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var module = await db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
            .Where(m => m.Id == moduleId)
            .Select(m => new { m.Id, m.SubjectName, m.Code, Students = m.Students.Count })
            .SingleAsync(cancellationToken);
        var tests = await owned.Tests().AsNoTracking()
            .Where(t => t.ModuleId == moduleId && (includePractice || t.Kind != Domain.Tests.TestKind.Practice))
            .OrderBy(t => t.AvailableFrom)
            .Select(t => new { t.Id, t.Title, t.Status, t.AvailableFrom, t.AvailableUntil, t.PassingPercent })
            .ToListAsync(cancellationToken);
        var latest = await LatestAttemptsAsync(tests.ConvertAll(t => t.Id), includeQuestions: false, includePractice, cancellationToken);

        var rows = tests.ConvertAll(t =>
        {
            var mine = latest.Where(a => a.TestId == t.Id).ToList();
            var finished = mine.Where(a => a.Status.IsFinished() && a.Percent is not null).ToList();
            return new ModuleTestStatisticsDto(t.Id, t.Title, t.Status, t.AvailableFrom, t.AvailableUntil, mine.Count,
                finished.Count(a => !a.Status.IsTerminated()), finished.Count(a => a.Status.IsTerminated()),
                ScoreStatistics.Summarise(finished.ConvertAll(a => a.Percent!.Value), t.PassingPercent));
        });

        // Pass rate of the pooled summary uses each test's own pass mark.
        var pooled = latest.Where(a => a.Status.IsFinished() && a.Percent is not null).ToList();
        var passMarks = tests.ToDictionary(t => t.Id, t => t.PassingPercent);
        var overall = ScoreStatistics.Summarise(pooled.ConvertAll(a => a.Percent!.Value), 0) with
        {
            PassRate = pooled.Count == 0
                ? null
                : ScoreStatistics.Round(100m * pooled.Count(a => a.Percent >= passMarks[a.TestId]) / pooled.Count),
        };
        return new ModuleStatisticsDto(module.Id, module.SubjectName, module.Code, module.Students, overall, rows);
    }

    private ItemStatisticsDto Item(Question question, List<Attempt> finished)
    {
        var slots = finished
            .Select(a => (Attempt: a, Slot: a.Questions.FirstOrDefault(s => s.QuestionId == question.Id)))
            .Where(x => x.Slot is not null)
            .ToList();
        var graded = slots.Where(x => !IsPendingManual(question, x.Slot!)).ToList();
        var responses = graded.ConvertAll(x => new ItemResponse(
            x.Attempt.Id,
            x.Attempt.Percent ?? 0,
            question.Points == 0 ? 0 : Math.Clamp((x.Slot!.PointsAwarded ?? 0) / question.Points, 0, 1),
            x.Slot!.Answer is not null,
            x.Slot.VisitCount > 0 ? x.Slot.TotalTimeMs : null));
        var metrics = ItemAnalysis.Analyse(responses);
        var answered = slots.Select(x => x.Slot!).ToList();
        var options = AnswerDistribution.Options(question, answered);

        return new ItemStatisticsDto(
            question.Id,
            question.OrderIndex,
            question.Type,
            question.Text,
            question.Points,
            slots.Count,
            answered.Count(s => s.Answer is not null),
            metrics.Difficulty,
            metrics.Discrimination,
            metrics.PointBiserial,
            metrics.AverageTimeMs,
            metrics.MedianTimeMs,
            options,
            AnswerDistribution.MostCommonWrong(question, answered, options),
            metrics.ReviewReasons.Count > 0,
            metrics.ReviewReasons);
    }

    private bool IsPendingManual(Question question, AttemptQuestion slot) =>
        slot.Answer is not null && !slot.ManuallyGraded && grading.Grade(question, slot.Answer).PendingManual;

    /// <summary>Latest counted attempt per (test, student).</summary>
    private async Task<List<Attempt>> LatestAttemptsAsync(List<Guid> testIds, bool includeQuestions, bool includePractice,
        CancellationToken cancellationToken)
    {
        var query = db.Attempts.AsNoTracking()
            .Where(a => testIds.Contains(a.TestId) && a.Status != AttemptStatus.Voided && (includePractice || !a.IsPractice));
        if (includeQuestions)
        {
            query = query.Include(a => a.Questions);
        }

        var attempts = await query.ToListAsync(cancellationToken);
        return attempts.GroupBy(a => (a.TestId, a.StudentId)).Select(g => g.MaxBy(a => a.AttemptNumber)!).ToList();
    }
}
