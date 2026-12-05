using ApecShield.Domain.Gradebook;

namespace ApecShield.UnitTests.Academic;

public sealed class GradingScaleTests
{
    private static readonly GradingScale Scale = GradingScale.Create("KZ", KazakhstanGradingScale.Bands.ToList());

    [Theory]
    [InlineData("0", "F", 2)]
    [InlineData("49.99", "F", 2)]
    [InlineData("50", "D", 3)]
    [InlineData("54.99", "D", 3)]
    [InlineData("55", "D+", 3)]
    [InlineData("74.99", "C+", 3)]
    [InlineData("75", "B−", 4)]
    [InlineData("89.99", "B+", 4)]
    [InlineData("90", "A−", 5)]
    [InlineData("94.99", "A−", 5)]
    [InlineData("95", "A", 5)]
    [InlineData("100", "A", 5)]
    public void BandFor_FollowsTheKazakhstanScale(string percent, string letter, int traditional)
    {
        var band = Scale.BandFor(decimal.Parse(percent, System.Globalization.CultureInfo.InvariantCulture));
        band.Letter.ShouldBe(letter);
        band.Traditional.ShouldBe(traditional);
    }

    [Fact]
    public void BandFor_ClampsOutOfRangeValues()
    {
        Scale.BandFor(-5).Letter.ShouldBe("F");
        Scale.BandFor(120).Letter.ShouldBe("A");
        Scale.BandFor(95).Gpa.ShouldBe(4.00m);
        Scale.BandFor(50).Gpa.ShouldBe(1.00m);
    }

    [Fact]
    public void Create_RejectsAScaleWithoutAZeroBand() =>
        Should.Throw<ApecShield.Domain.Common.DomainException>(() =>
            GradingScale.Create("Broken", [new GradeBand(50, "P", 1, 3)]));
}
