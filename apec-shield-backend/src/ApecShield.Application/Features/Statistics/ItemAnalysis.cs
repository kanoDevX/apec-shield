namespace ApecShield.Application.Features.Statistics;

/// <summary>
/// Classical item analysis: difficulty index p, upper/lower 27 % discrimination D and the
/// point-biserial correlation, plus time on the question. Metrics that need more data than given
/// (fewer than <see cref="MinForDiscrimination"/> attempts, or no variance) are <c>null</c>.
/// </summary>
public static class ItemAnalysis
{
    public const decimal GroupShare = 0.27m;
    public const int MinForDiscrimination = 4;
    public const decimal TooHard = 0.2m;
    public const decimal TooEasy = 0.95m;
    public const decimal LowDiscrimination = 0.1m;

    public const string TooHardCode = "TOO_HARD";
    public const string TooEasyCode = "TOO_EASY";
    public const string LowDiscriminationCode = "LOW_DISCRIMINATION";

    public static ItemMetrics Analyse(IReadOnlyList<ItemResponse> responses)
    {
        ArgumentNullException.ThrowIfNull(responses);
        if (responses.Count == 0)
        {
            return new ItemMetrics(null, null, null, null, null, []);
        }

        var p = responses.Average(r => r.Score);
        var discrimination = Discrimination(responses);
        var pointBiserial = Correlation(responses);
        var times = responses.Where(r => r.TimeMs is > 0).Select(r => (decimal)r.TimeMs!.Value).ToList();

        var reasons = new List<string>();
        if (p < TooHard)
        {
            reasons.Add(TooHardCode);
        }

        if (p > TooEasy)
        {
            reasons.Add(TooEasyCode);
        }

        if (discrimination < LowDiscrimination)
        {
            reasons.Add(LowDiscriminationCode);
        }

        return new ItemMetrics(
            Round3(p),
            discrimination is { } d ? Round3(d) : null,
            pointBiserial is { } r ? Round3(r) : null,
            times.Count == 0 ? null : (long)Math.Round(times.Average()),
            times.Count == 0 ? null : (long)Math.Round(ScoreStatistics.Median(times)),
            reasons);
    }

    private static decimal? Discrimination(IReadOnlyList<ItemResponse> responses)
    {
        if (responses.Count < MinForDiscrimination)
        {
            return null;
        }

        var group = Math.Max(1, (int)Math.Round(responses.Count * GroupShare, MidpointRounding.AwayFromZero));
        var ranked = responses.OrderByDescending(r => r.TotalPercent).ThenBy(r => r.AttemptId).ToList();
        var upper = ranked.Take(group).Average(r => r.Score);
        var lower = ranked.Skip(ranked.Count - group).Average(r => r.Score);
        return upper - lower;
    }

    /// <summary>Pearson correlation of item score and total percent (= point-biserial for 0/1 items).</summary>
    private static decimal? Correlation(IReadOnlyList<ItemResponse> responses)
    {
        if (responses.Count < 3)
        {
            return null;
        }

        var xs = responses.Select(r => (double)r.Score).ToList();
        var ys = responses.Select(r => (double)r.TotalPercent).ToList();
        var meanX = xs.Average();
        var meanY = ys.Average();
        double covariance = 0, varianceX = 0, varianceY = 0;
        for (var i = 0; i < xs.Count; i++)
        {
            var dx = xs[i] - meanX;
            var dy = ys[i] - meanY;
            covariance += dx * dy;
            varianceX += dx * dx;
            varianceY += dy * dy;
        }

        if (varianceX <= double.Epsilon || varianceY <= double.Epsilon)
        {
            return null;
        }

        return (decimal)(covariance / Math.Sqrt(varianceX * varianceY));
    }

    private static decimal Round3(decimal value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);
}
