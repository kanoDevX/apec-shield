using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Gradebook;
using ApecShield.Infrastructure.Documents.Pdf;
using ApecShield.Infrastructure.Gradebook;

namespace ApecShield.Infrastructure.Documents;

/// <summary>Turns a student's attempts at one test into a document line, counting them as the gradebook does.</summary>
internal static class DocumentGrades
{
    public static GradeLine Line(IReadOnlyList<AttemptScore> attempts, GradeAggregation aggregation, GradingScale scale)
    {
        ArgumentNullException.ThrowIfNull(attempts);
        ArgumentNullException.ThrowIfNull(scale);
        var cell = GradebookCalculator.Cell(Guid.Empty, aggregation, attempts.Select(a => a.Fact).ToList(), scale, appealOpen: false);
        var finished = attempts.Where(a => a.Fact.Status.IsFinished()).OrderBy(a => a.Fact.AttemptNumber).ToList();
        if (finished.Count == 0)
        {
            var status = cell.Badges.Contains(GradeBadge.InProgress) ? RecordStatus.InProgress : RecordStatus.Absent;
            return new GradeLine(null, null, null, null, null, status);
        }

        var shown = aggregation == GradeAggregation.Last ? finished[^1] : finished.MaxBy(a => a.Fact.Percent ?? 0m) ?? finished[^1];
        var percent = cell.Percent ?? 0m;
        return new GradeLine(shown.Score, shown.MaxScore, percent, cell.Letter, scale.BandFor(percent).Traditional, StatusOf(cell));
    }

    public static DateTimeOffset? DateOf(IReadOnlyList<AttemptScore> attempts) =>
        attempts.Where(a => a.Fact.Status.IsFinished()).Select(a => (DateTimeOffset?)a.StartedAt).Max();

    private static RecordStatus StatusOf(GradebookCellDto cell)
    {
        if (cell.Badges.Contains(GradeBadge.Terminated))
        {
            return RecordStatus.Terminated;
        }

        return cell.Badges.Contains(GradeBadge.PendingGrading) ? RecordStatus.Pending : RecordStatus.Completed;
    }
}
