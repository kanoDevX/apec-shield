using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Gradebook;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>
/// Pure gradebook arithmetic (F11): the counted percentage of a test by its aggregation, the cell badges, the weighted
/// total and its letter / GPA / traditional grade. A test without a finished attempt counts as 0%. When the weights do
/// not sum to 100 the total is normalised by their actual sum (the gradebook then warns that it is not final).
/// </summary>
internal static class GradebookCalculator
{
    public static GradebookCellDto Cell(Guid testId, GradeAggregation aggregation, IReadOnlyList<AttemptGradeFact> attempts,
        GradingScale scale, bool appealOpen)
    {
        ArgumentNullException.ThrowIfNull(attempts);
        ArgumentNullException.ThrowIfNull(scale);
        var finished = attempts.Where(a => a.Status.IsFinished()).OrderBy(a => a.AttemptNumber).ToList();
        var badges = new List<GradeBadge>();
        if (attempts.Any(a => a.Status.IsActive()))
        {
            badges.Add(GradeBadge.InProgress);
        }

        if (finished.Count == 0)
        {
            badges.Insert(0, GradeBadge.Missing);
            AddAppeal(badges, appealOpen);
            return new GradebookCellDto(testId, null, null, 0, badges);
        }

        var counted = aggregation switch
        {
            GradeAggregation.Last => [finished[^1]],
            GradeAggregation.Average => finished,
            _ => [finished.MaxBy(a => a.Percent ?? 0m)!],
        };
        var percent = decimal.Round(counted.Average(a => a.Percent ?? 0m), 2);
        if (counted.Exists(a => a.GradingStatus == GradingStatus.PendingManual))
        {
            badges.Add(GradeBadge.PendingGrading);
        }

        if (counted.Exists(a => a.ViolationCount > 0))
        {
            badges.Add(GradeBadge.Violation);
        }

        if (counted.Exists(a => a.Status.IsTerminated()))
        {
            badges.Add(GradeBadge.Terminated);
        }

        AddAppeal(badges, appealOpen);
        return new GradebookCellDto(testId, percent, scale.BandFor(percent).Letter, finished.Count, badges);
    }

    /// <summary>Σ(weight × percent) / Σ weight, missing cells as 0; 0 when there are no weights.</summary>
    public static decimal Weighted(IReadOnlyList<(decimal Weight, decimal? Percent)> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var total = cells.Sum(c => c.Weight);
        return total == 0 ? 0m : decimal.Round(cells.Sum(c => c.Weight * (c.Percent ?? 0m)) / total, 2);
    }

    public static GradeSummaryDto Summary(decimal percent, GradingScale scale)
    {
        ArgumentNullException.ThrowIfNull(scale);
        var band = scale.BandFor(percent);
        return new GradeSummaryDto(percent, band.Letter, band.Gpa, band.Traditional);
    }

    public static bool IsFinal(decimal weightTotal) => weightTotal == 100m;

    private static void AddAppeal(List<GradeBadge> badges, bool appealOpen)
    {
        if (appealOpen)
        {
            badges.Add(GradeBadge.AppealOpen);
        }
    }
}
