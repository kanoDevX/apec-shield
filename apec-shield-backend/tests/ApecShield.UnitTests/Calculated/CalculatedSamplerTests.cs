using System.Security.Cryptography;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.UnitTests.Calculated;

public sealed class CalculatedSamplerTests
{
    private static Func<int, int> Seeded(int seed)
    {
        var random = new Random(seed);
        return random.Next;
    }

    /// <summary>Property: every drawn value is min + k·step, rounded to its decimals and inside the range.</summary>
    [Fact]
    public void Property_DrawnValues_AreOnTheGridAndInRange()
    {
        var random = new Random(11);
        for (var i = 0; i < 500; i++)
        {
            var decimals = random.Next(0, 4);
            var step = (decimal)Math.Pow(10, -decimals) * random.Next(1, 20);
            var min = Math.Round((decimal)(random.NextDouble() * 200) - 100, decimals);
            var max = min + (step * random.Next(0, 1000));
            var variable = new CalculatedVariable("v", min, max, step, decimals);
            for (var j = 0; j < 20; j++)
            {
                var value = CalculatedSampler.Draw(variable, random.Next);
                value.ShouldBeInRange(min, max);
                ((value - min) % step).ShouldBe(0m);
                decimal.Round(value, decimals).ShouldBe(value);
            }
        }
    }

    [Fact]
    public void Draw_CoversTheWholeGrid()
    {
        var variable = new CalculatedVariable("v", 1, 2, 0.25m, 2);
        var seen = Enumerable.Range(0, 400).Select(_ => CalculatedSampler.Draw(variable, RandomNumberGenerator.GetInt32)).ToHashSet();
        seen.Order().ShouldBe([1m, 1.25m, 1.5m, 1.75m, 2m]);
        CalculatedSampler.Draw(new CalculatedVariable("c", 7, 7, 1, 0), RandomNumberGenerator.GetInt32).ShouldBe(7m);
    }

    [Fact]
    public void Draw_ClampsRoundingBackIntoTheRange() =>
        CalculatedSampler.Draw(new CalculatedVariable("v", 0.004m, 0.006m, 0.001m, 2), _ => 0).ShouldBe(0.004m);

    [Fact]
    public void Sample_ComputesTheExpectedValueFromTheDrawnValues()
    {
        var key = CalculatedKeyTests.Hydrostatic();
        for (var i = 0; i < 200; i++)
        {
            var variant = CalculatedSampler.Sample(key, Seeded(i));
            variant.Expected.ShouldBe(0.0981 * (double)variant.Values["rho"] * (double)variant.Values["h"], 1e-9);
            CalculatedVariant.ParseValues(variant.ValuesJson()).ShouldBe(variant.Values);
        }
    }

    [Fact]
    public void ParseValues_OfNothing_IsEmpty()
    {
        CalculatedVariant.ParseValues(null).ShouldBeEmpty();
        CalculatedVariant.ParseValues("null").ShouldBeEmpty();
    }

    [Fact]
    public void Sample_RedrawsValuesThatBreakTheFormula()
    {
        // x = 0 divides by zero; one of the other values always comes up within 20 draws.
        var key = new CalculatedKey([new CalculatedVariable("x", 0, 1, 1, 0)], "1 / x", new CalculatedTolerance(ToleranceType.Absolute, 0));
        var zeroFirst = new Queue<int>([0, 0, 0, 1]);
        CalculatedSampler.Sample(key, _ => zeroFirst.Dequeue()).Values["x"].ShouldBe(1m);
    }

    [Fact]
    public void Sample_OfAFormulaThatNeverWorks_IsUnstable()
    {
        var key = new CalculatedKey([new CalculatedVariable("x", -5, -1, 1, 0)], "sqrt(x)", new CalculatedTolerance(ToleranceType.Absolute, 0));
        Should.Throw<DomainException>(() => CalculatedSampler.Sample(key, Seeded(1))).Code.ShouldBe(FormulaErrors.Unstable);
        CalculatedSampler.StabilityProblem(key, CalculatedSampler.PublishSamples, Seeded(1)).ShouldBe(FormulaErrors.Unstable);
        CalculatedSampler.StabilityProblem(CalculatedKeyTests.Hydrostatic(), CalculatedSampler.PublishSamples, RandomNumberGenerator.GetInt32)
            .ShouldBeNull();
    }

    [Fact]
    public void SharedValues_AreReused_UnlessTheyBreakTheFormula()
    {
        var key = CalculatedKeyTests.Hydrostatic() with { SharedVariableGroup = "well" };
        var shared = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["rho"] = 1.3m };
        for (var i = 0; i < 50; i++)
        {
            CalculatedSampler.Sample(key, Seeded(i), shared).Values["rho"].ShouldBe(1.3m);
        }

        var inverse = new CalculatedKey([new CalculatedVariable("x", 0, 5, 1, 0)], "1 / x", new CalculatedTolerance(ToleranceType.Absolute, 0));
        var zero = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["x"] = 0 };
        CalculatedSampler.Sample(inverse, Seeded(3), zero).Values["x"].ShouldNotBe(0m);
    }

    /// <summary>Two attempts almost never see the same values (the anti-cheating point of calculated questions).</summary>
    [Fact]
    public void Property_TwoAttempts_GetDifferentValues()
    {
        var key = CalculatedKeyTests.Hydrostatic();
        var same = 0;
        for (var i = 0; i < 1000; i++)
        {
            var a = CalculatedSampler.Sample(key, RandomNumberGenerator.GetInt32);
            var b = CalculatedSampler.Sample(key, RandomNumberGenerator.GetInt32);
            if (a.Values["rho"] == b.Values["rho"] && a.Values["h"] == b.Values["h"])
            {
                same++;
            }
        }

        // 36 × 41 combinations: about 1 collision in 1476.
        same.ShouldBeLessThan(10);
    }
}
