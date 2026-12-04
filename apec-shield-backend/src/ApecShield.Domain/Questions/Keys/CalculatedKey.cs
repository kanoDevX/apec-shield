using System.Text.RegularExpressions;
using ApecShield.Domain.Questions.Calculated;

namespace ApecShield.Domain.Questions.Keys;

/// <summary>
/// A parametric (calculated) question (spec §5, BE11): every attempt draws its own variable values, the text
/// shows them through <c>{name}</c> placeholders and the expected answer is <see cref="Formula"/> evaluated
/// with them. Kept server-side only — the formula, the ranges and the expected value never reach a student.
/// </summary>
/// <param name="Variables">1–8 variables.</param>
/// <param name="Formula">The answer formula (see <see cref="Calculated.Formula"/>).</param>
/// <param name="Tolerance">How far a student's answer may be from the expected value.</param>
/// <param name="AnswerDecimals">Decimals of the displayed correct answer (0–10); an answer rounded like that is accepted.</param>
/// <param name="Unit">Unit shown next to the answer field (display only).</param>
/// <param name="SharedVariableGroup">Questions of one attempt in the same group reuse the values of same-named variables.</param>
public sealed partial record CalculatedKey(
    IReadOnlyList<CalculatedVariable> Variables,
    string Formula,
    CalculatedTolerance Tolerance,
    int AnswerDecimals = 2,
    string? Unit = null,
    string? SharedVariableGroup = null) : AnswerKey
{
    public const int MaxVariables = 8;
    public const int MaxDecimals = 6;
    public const int MaxAnswerDecimals = 10;
    public const int MaxUnit = 20;

    /// <summary>Range bound so that <c>min + k·step</c> stays exact in <see cref="decimal"/> and finite as a double.</summary>
    public const decimal MaxMagnitude = 1_000_000_000_000m;

    /// <summary>A variable has at most this many steps (the CSPRNG draws an <see cref="int"/>).</summary>
    public const decimal MaxSteps = 1_000_000_000m;

    public override string? Validate(QuestionType type)
    {
        if (type != QuestionType.Calculated)
        {
            return "KEY_TYPE_MISMATCH";
        }

        return VariablesProblem() ?? OtherProblem() ?? FormulaProblem()?.Code;
    }

    /// <summary>The parse problem of <see cref="Formula"/> (code and position), or <c>null</c>.</summary>
    public FormulaException? FormulaProblem()
    {
        Calculated.Formula.TryParse(Formula, VariableNames(), out var error);
        return error;
    }

    /// <summary>The parsed formula. Call only on a valid key.</summary>
    public Formula Compile() => Calculated.Formula.Parse(Formula, VariableNames());

    /// <summary>
    /// Whether <paramref name="answer"/> is right for an attempt whose expected value is <paramref name="expected"/>:
    /// within the tolerance (plus a 1e-9 relative slack for binary rounding), or equal to the expected value rounded to
    /// <see cref="AnswerDecimals"/> (what the teacher asked students to give).
    /// </summary>
    public bool Accepts(double answer, double expected)
    {
        if (!double.IsFinite(answer) || !double.IsFinite(expected))
        {
            return false;
        }

        var slack = 1e-9 * Math.Max(1, Math.Abs(expected));
        var tolerance = (double)Tolerance.Value * (Tolerance.Type == ToleranceType.Relative ? Math.Abs(expected) : 1);
        if (Math.Abs(answer - expected) <= tolerance + slack)
        {
            return true;
        }

        var rounded = Math.Round(expected, AnswerDecimals, MidpointRounding.AwayFromZero);
        return Math.Abs(answer - rounded) <= slack;
    }

    private string[] VariableNames() => Variables?.Select(v => v?.Name ?? string.Empty).ToArray() ?? [];

    private string? VariablesProblem()
    {
        if (Variables is null || Variables.Count is < 1 or > MaxVariables)
        {
            return "CALC_VARIABLES_COUNT";
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var variable in Variables)
        {
            if (variable is null)
            {
                return "CALC_VARIABLE_INVALID";
            }

            if (variable.Problem() is { } problem)
            {
                return problem;
            }

            if (!names.Add(variable.Name))
            {
                return "CALC_VARIABLE_DUPLICATE";
            }
        }

        return null;
    }

    private string? OtherProblem()
    {
        if (Tolerance is null || !Enum.IsDefined(Tolerance.Type) || Tolerance.Value < 0
            || (Tolerance.Type == ToleranceType.Relative && Tolerance.Value > 1) || Tolerance.Value > MaxMagnitude)
        {
            return "CALC_TOLERANCE_INVALID";
        }

        if (AnswerDecimals is < 0 or > MaxAnswerDecimals)
        {
            return "CALC_ANSWER_DECIMALS_INVALID";
        }

        if (Unit is { Length: > MaxUnit })
        {
            return "CALC_UNIT_INVALID";
        }

        return SharedVariableGroup is null || GroupPattern().IsMatch(SharedVariableGroup) ? null : "CALC_GROUP_INVALID";
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex GroupPattern();
}
