namespace ApecShield.Domain.Questions.Calculated;

/// <summary>An allowed function with its arity.</summary>
internal sealed record FormulaFunction(string Name, int MinArgs, int MaxArgs, Func<double[], double> Apply)
{
    /// <summary>Largest digit count of <c>round(x, n)</c> (the limit of <see cref="Math.Round(double, int)"/>).</summary>
    private const int MaxRoundDigits = 15;

    private const int MaxListArgs = 10;

    public static readonly IReadOnlyDictionary<string, FormulaFunction> All = new FormulaFunction[]
    {
        new("sqrt", 1, 1, a => Math.Sqrt(a[0])),
        new("abs", 1, 1, a => Math.Abs(a[0])),
        new("ln", 1, 1, a => Math.Log(a[0])),
        new("log10", 1, 1, a => Math.Log10(a[0])),
        new("exp", 1, 1, a => Math.Exp(a[0])),
        new("sin", 1, 1, a => Math.Sin(a[0])),
        new("cos", 1, 1, a => Math.Cos(a[0])),
        new("tan", 1, 1, a => Math.Tan(a[0])),
        new("asin", 1, 1, a => Math.Asin(a[0])),
        new("acos", 1, 1, a => Math.Acos(a[0])),
        new("atan", 1, 1, a => Math.Atan(a[0])),
        new("min", 2, MaxListArgs, a => a.Aggregate(Math.Min)),
        new("max", 2, MaxListArgs, a => a.Aggregate(Math.Max)),
        new("pow", 2, 2, a => Math.Pow(a[0], a[1])),
        new("round", 1, 2, Round),
    }.ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Named constants (case-insensitive like the functions).</summary>
    public static readonly IReadOnlyDictionary<string, double> Constants =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["pi"] = Math.PI, ["e"] = Math.E };

    /// <summary>Names a variable may not take.</summary>
    public static bool IsReserved(string name) => All.ContainsKey(name) || Constants.ContainsKey(name);

    /// <summary><c>round(x)</c> or <c>round(x, n)</c> with whole <c>n</c> in 0–15, half away from zero; otherwise NaN.</summary>
    private static double Round(double[] a)
    {
        var digits = a.Length > 1 ? a[1] : 0;
        if (!double.IsFinite(a[0]) || Math.Abs(digits - Math.Floor(digits)) > 0 || digits is < 0 or > MaxRoundDigits)
        {
            return double.NaN;
        }

        return Math.Round(a[0], (int)digits, MidpointRounding.AwayFromZero);
    }
}
