using ApecShield.Application.Features.Statistics;

namespace ApecShield.UnitTests.Results;

public sealed class StatisticsTests
{
    [Fact]
    public void Summarise_ComputesMeanMedianStdDevAndPassRate()
    {
        var summary = ScoreStatistics.Summarise([40m, 60m, 80m, 100m], passingPercent: 60m);

        summary.Count.ShouldBe(4);
        summary.Mean.ShouldBe(70m);
        summary.Median.ShouldBe(70m);
        summary.StdDev.ShouldBe(22.36m); // population: sqrt(500)
        summary.Min.ShouldBe(40m);
        summary.Max.ShouldBe(100m);
        summary.PassRate.ShouldBe(75m);
        ScoreStatistics.Summarise([], 50m).Mean.ShouldBeNull();
    }

    [Fact]
    public void Histogram_HasTenBuckets_AndPutsOneHundredInTheLast()
    {
        var buckets = ScoreStatistics.Histogram([0m, 9.99m, 10m, 55m, 100m]);

        buckets.Count.ShouldBe(10);
        buckets[0].Count.ShouldBe(2);
        buckets[1].Count.ShouldBe(1);
        buckets[5].Count.ShouldBe(1);
        buckets[9].ShouldBe(new HistogramBucketDto(90, 100, 1));
    }

    [Fact]
    public void ItemAnalysis_PerfectlyDiscriminatingItem()
    {
        // The four best attempts answered correctly, the four weakest did not.
        var responses = Enumerable.Range(0, 8)
            .Select(i => new ItemResponse(Guid.NewGuid(), 10m * (i + 1), i >= 4 ? 1m : 0m, Answered: true, TimeMs: 1000 * (i + 1)))
            .ToList();

        var metrics = ItemAnalysis.Analyse(responses);

        metrics.Difficulty.ShouldBe(0.5m);
        metrics.Discrimination.ShouldBe(1m);
        metrics.PointBiserial!.Value.ShouldBeGreaterThan(0.8m);
        metrics.AverageTimeMs.ShouldBe(4500);
        metrics.MedianTimeMs.ShouldBe(4500);
        metrics.ReviewReasons.ShouldBeEmpty();
    }

    [Fact]
    public void ItemAnalysis_FlagsTooEasyItemsWithoutDiscrimination()
    {
        var responses = Enumerable.Range(0, 6)
            .Select(i => new ItemResponse(Guid.NewGuid(), 50m + i, 1m, Answered: true, TimeMs: null))
            .ToList();

        var metrics = ItemAnalysis.Analyse(responses);

        metrics.Difficulty.ShouldBe(1m);
        metrics.PointBiserial.ShouldBeNull("no variance in the item score");
        metrics.ReviewReasons.ShouldBe([ItemAnalysis.TooEasyCode, ItemAnalysis.LowDiscriminationCode]);
    }

    [Fact]
    public void ItemAnalysis_TooFewAttempts_LeavesDiscriminationOpen()
    {
        var metrics = ItemAnalysis.Analyse([new ItemResponse(Guid.NewGuid(), 10m, 0m, Answered: false, TimeMs: null)]);

        metrics.Difficulty.ShouldBe(0m);
        metrics.Discrimination.ShouldBeNull();
        metrics.ReviewReasons.ShouldBe([ItemAnalysis.TooHardCode]);
    }
}
