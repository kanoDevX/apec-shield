using System.Text.Json;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Statistics;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Content;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>
/// Body of a quality review (F23): the test's own questions and their aggregated item statistics (p, D, point-biserial,
/// option counts, median time). Nothing about individual students is sent — not even the most common wrong answer,
/// which is a student's own text.
/// </summary>
internal sealed class QualityReviewBuilder(OwnedContent owned, ITestStatisticsService statistics)
{
    public async Task<Result<PreparedBody>> BuildAsync(Guid testId, string language, CancellationToken cancellationToken)
    {
        var test = await owned.Tests(ModulePermission.ViewResults).AsNoTracking().Include(t => t.Questions)
            .ThenInclude(q => q.Options).AsSplitQuery().SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var questions = AiAssistContent.Ordered(test.FixedQuestions);
        if (questions.Count == 0)
        {
            return Error.Conflict(AiErrors.NoQuestions, "The test has no questions of its own to review.");
        }

        var stats = await statistics.GetTestAsync(testId, includePractice: false, cancellationToken);
        var items = stats.IsSuccess ? stats.Value.Items.ToDictionary(i => i.QuestionId) : [];
        var settings = test.CurrentSettings();
        return new PreparedBody((jobId, map) =>
        {
            var reviewed = questions.Select((q, i) => AiAssistContent.Review(q, map.Add(PseudonymKind.Question, q.Id), i + 1)).ToList();
            var itemStats = questions.Where(q => items.ContainsKey(q.Id))
                .Select(q => Stats(q, items[q.Id], map.Add(PseudonymKind.Question, q.Id))).ToList();
            var request = new QualityReviewRequest(jobId, language, Application.Common.LanguageCodes.FromContentLanguage(test.Language),
                settings.DurationMinutes, reviewed, itemStats.Count == 0 ? null : itemStats, settings.ShuffleOptions);
            return JsonSerializer.Serialize(request, AiJson.Options);
        }, questions.Count);
    }

    private static ReviewItemStats Stats(Question question, ItemStatisticsDto item, string reference)
    {
        var counts = item.Options.ToDictionary(o => o.OptionId, o => o.Count, StringComparer.OrdinalIgnoreCase);
        var options = question.Options.OrderBy(o => o.OrderIndex).Select(o => counts.GetValueOrDefault(o.Id.ToString())).ToList();
        return new ReviewItemStats(reference, item.Served, item.Answered, item.Difficulty, item.Discrimination, item.PointBiserial,
            item.MedianTimeMs, options.Count == 0 ? null : options);
    }
}
