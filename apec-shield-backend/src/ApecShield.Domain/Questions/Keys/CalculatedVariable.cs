using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ApecShield.Domain.Questions.Calculated;

namespace ApecShield.Domain.Questions.Keys;

/// <summary>A variable drawn per attempt as <c>Min + k·Step</c> (k uniform) rounded to <see cref="Decimals"/>.</summary>
public sealed partial record CalculatedVariable(string Name, decimal Min, decimal Max, decimal Step, int Decimals, string? Unit = null)
{
    /// <summary>Number of values above <see cref="Min"/> (k ranges over 0..Steps).</summary>
    [JsonIgnore]
    public int Steps => (int)decimal.Floor((Max - Min) / Step);

    internal string? Problem()
    {
        if (Name is null || !NamePattern().IsMatch(Name) || FormulaFunction.IsReserved(Name))
        {
            return "CALC_VARIABLE_NAME_INVALID";
        }

        if (Step <= 0 || Min > Max || Math.Abs(Min) > CalculatedKey.MaxMagnitude || Math.Abs(Max) > CalculatedKey.MaxMagnitude
            || (Max - Min) / Step > CalculatedKey.MaxSteps)
        {
            return "CALC_VARIABLE_RANGE_INVALID";
        }

        if (Decimals is < 0 or > CalculatedKey.MaxDecimals)
        {
            return "CALC_VARIABLE_DECIMALS_INVALID";
        }

        return Unit is { Length: > CalculatedKey.MaxUnit } ? "CALC_UNIT_INVALID" : null;
    }

    [GeneratedRegex("^[a-zA-Z_][a-zA-Z0-9_]{0,15}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex NamePattern();
}
