using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Domain.Questions.Calculated;

/// <summary>
/// Draws variable values. <c>next(n)</c> must return a uniform integer in <c>[0, n)</c>: the exam uses the CSPRNG
/// (<see cref="System.Security.Cryptography.RandomNumberGenerator.GetInt32(int)"/>), tests a seeded generator.
/// Values whose formula result is NaN or ∞ (division by zero, <c>sqrt</c> of a negative, overflow) are drawn again,
/// at most <see cref="MaxTries"/> times.
/// </summary>
public static class CalculatedSampler
{
    public const int MaxTries = 20;

    /// <summary>Samples checked before a test with the question can be published (BE11 §1).</summary>
    public const int PublishSamples = 1000;

    /// <summary>One value: <c>Min + k·Step</c> with uniform k, rounded half away from zero, kept inside the range.</summary>
    public static decimal Draw(CalculatedVariable variable, Func<int, int> next)
    {
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(next);
        var k = next(variable.Steps + 1);
        var value = Math.Round(variable.Min + (k * variable.Step), variable.Decimals, MidpointRounding.AwayFromZero);
        return Math.Clamp(value, variable.Min, variable.Max);
    }

    /// <summary>
    /// A variant with a finite expected value, or <c>null</c> after <see cref="MaxTries"/> failures. Variables named in
    /// <paramref name="fixedValues"/> (a shared variable group) keep those values; only the others are drawn again.
    /// </summary>
    public static CalculatedVariant? TrySample(CalculatedKey key, Formula formula, Func<int, int> next,
        IReadOnlyDictionary<string, decimal>? fixedValues = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(formula);
        for (var attempt = 0; attempt < MaxTries; attempt++)
        {
            var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var variable in key.Variables)
            {
                values[variable.Name] = fixedValues is not null && fixedValues.TryGetValue(variable.Name, out var shared)
                    ? shared
                    : Draw(variable, next);
            }

            var expected = Evaluate(formula, values);
            if (double.IsFinite(expected))
            {
                return new CalculatedVariant(values, expected);
            }
        }

        return null;
    }

    /// <summary>
    /// A variant for an attempt. When the shared values make the formula fail, the question gets values of its own;
    /// a formula that fails even then throws <c>FORMULA_UNSTABLE</c> (publishing checks 1000 samples, so this is rare).
    /// </summary>
    public static CalculatedVariant Sample(CalculatedKey key, Func<int, int> next, IReadOnlyDictionary<string, decimal>? fixedValues = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        var formula = key.Compile();
        return TrySample(key, formula, next, fixedValues)
            ?? (fixedValues is null ? null : TrySample(key, formula, next))
            ?? throw new DomainException(FormulaErrors.Unstable, "The formula gives no finite result for the drawn values.");
    }

    /// <summary><c>FORMULA_UNSTABLE</c> when any of <paramref name="samples"/> draws finds no finite result, else <c>null</c>.</summary>
    public static string? StabilityProblem(CalculatedKey key, int samples, Func<int, int> next)
    {
        ArgumentNullException.ThrowIfNull(key);
        var formula = key.Compile();
        for (var i = 0; i < samples; i++)
        {
            if (TrySample(key, formula, next) is null)
            {
                return FormulaErrors.Unstable;
            }
        }

        return null;
    }

    public static double Evaluate(Formula formula, IReadOnlyDictionary<string, decimal> values)
    {
        ArgumentNullException.ThrowIfNull(formula);
        ArgumentNullException.ThrowIfNull(values);
        return formula.Evaluate(values.ToDictionary(p => p.Key, p => (double)p.Value, StringComparer.Ordinal));
    }
}
