namespace ApecShield.Application.Features.Statistics;

/// <summary>Descriptive statistics and the 10 % histogram of attempt percentages.</summary>
public static class ScoreStatistics
{
    public const int BucketWidth = 10;

    public static ScoreSummaryDto Summarise(IReadOnlyCollection<decimal> percents, decimal passingPercent)
    {
        ArgumentNullException.ThrowIfNull(percents);
        if (percents.Count == 0)
        {
            return new ScoreSummaryDto(0, null, null, null, null, null, null);
        }

        var mean = percents.Average();
        var variance = percents.Sum(p => (p - mean) * (p - mean)) / percents.Count;
        return new ScoreSummaryDto(
            percents.Count,
            Round(mean),
            Round(Median(percents)),
            Round((decimal)Math.Sqrt((double)variance)),
            percents.Min(),
            percents.Max(),
            Round(100m * percents.Count(p => p >= passingPercent) / percents.Count));
    }

    public static IReadOnlyList<HistogramBucketDto> Histogram(IReadOnlyCollection<decimal> percents)
    {
        ArgumentNullException.ThrowIfNull(percents);
        var counts = new int[100 / BucketWidth];
        foreach (var percent in percents)
        {
            var index = (int)Math.Floor(Math.Clamp(percent, 0, 100) / BucketWidth);
            counts[Math.Min(index, counts.Length - 1)]++;
        }

        return counts.Select((count, i) => new HistogramBucketDto(i * BucketWidth, (i + 1) * BucketWidth, count)).ToList();
    }

    public static decimal Median(IReadOnlyCollection<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            throw new ArgumentException("At least one value is required.", nameof(values));
        }

        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
