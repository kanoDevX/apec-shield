using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Gradebook;
using ApecShield.Infrastructure.Gradebook;

namespace ApecShield.UnitTests.Academic;

public sealed class GradebookCalculatorTests
{
    private static readonly GradingScale Scale = GradingScale.Create("KZ", KazakhstanGradingScale.Bands.ToList());
    private static readonly Guid Student = Guid.NewGuid();
    private static readonly Guid Test = Guid.NewGuid();

    private static AttemptGradeFact Attempt(int number, decimal percent, AttemptStatus status = AttemptStatus.Submitted,
        GradingStatus grading = GradingStatus.Auto, int violations = 0) =>
        new(Student, Test, number, status, percent, grading, violations);

    [Fact]
    public void Weighted_IsTheWeightedAverage_MissingCountsAsZero()
    {
        GradebookCalculator.Weighted([(30m, 80m), (70m, 90m)]).ShouldBe(87m);
        GradebookCalculator.Weighted([(50m, 100m), (50m, null)]).ShouldBe(50m);
        GradebookCalculator.Weighted([]).ShouldBe(0m);
    }

    [Fact]
    public void Weighted_NormalisesWhenWeightsDoNotSumTo100()
    {
        GradebookCalculator.Weighted([(20m, 60m), (20m, 80m)]).ShouldBe(70m);
        GradebookCalculator.IsFinal(40m).ShouldBeFalse();
        GradebookCalculator.IsFinal(100m).ShouldBeTrue();
    }

    [Theory]
    [InlineData(GradeAggregation.Best, "90")]
    [InlineData(GradeAggregation.Last, "60")]
    [InlineData(GradeAggregation.Average, "75")]
    public void Cell_CountsAttemptsByAggregation(GradeAggregation aggregation, string expected)
    {
        var cell = GradebookCalculator.Cell(Test, aggregation, [Attempt(1, 90m), Attempt(2, 60m)], Scale, appealOpen: false);
        cell.Percent.ShouldBe(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
        cell.AttemptCount.ShouldBe(2);
    }

    [Fact]
    public void Cell_WithoutFinishedAttempt_IsMissing()
    {
        var cell = GradebookCalculator.Cell(Test, GradeAggregation.Best, [], Scale, appealOpen: true);
        cell.Percent.ShouldBeNull();
        cell.Badges.ShouldBe([GradeBadge.Missing, GradeBadge.AppealOpen]);
    }

    [Fact]
    public void Cell_FlagsPendingGradingAndViolations()
    {
        var cell = GradebookCalculator.Cell(Test, GradeAggregation.Best,
            [Attempt(1, 70m, grading: GradingStatus.PendingManual, violations: 2)], Scale, appealOpen: false);
        cell.Badges.ShouldContain(GradeBadge.PendingGrading);
        cell.Badges.ShouldContain(GradeBadge.Violation);
        cell.Letter.ShouldBe("C+");
    }

    [Fact]
    public void Summary_GivesLetterGpaAndTraditionalGrade()
    {
        GradebookCalculator.Summary(95m, Scale).ShouldBe(new GradeSummaryDto(95m, "A", 4.00m, 5));
        GradebookCalculator.Summary(49.99m, Scale).ShouldBe(new GradeSummaryDto(49.99m, "F", 0.00m, 2));
    }
}
