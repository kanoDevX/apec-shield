using System.Globalization;
using System.Text;
using ApecShield.Domain.Questions.Calculated;

namespace ApecShield.UnitTests.Calculated;

public sealed class FormulaTests
{
    private static readonly string[] Vars = ["rho", "h", "x", "y"];

    private static double Eval(string formula, double rho = 1.2, double h = 2000, double x = 3, double y = 4) =>
        Formula.Parse(formula, Vars).Evaluate(new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["rho"] = rho, ["h"] = h, ["x"] = x, ["y"] = y,
        });

    private static FormulaException Fails(string? formula, IReadOnlyList<string>? variables = null) =>
        Should.Throw<FormulaException>(() => Formula.Parse(formula, variables ?? Vars));

    [Theory]
    [InlineData("0.0981 * rho * h", 235.44)]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("(1 + 2) * 3", 9)]
    [InlineData("2 ^ 3 ^ 2", 512)]
    [InlineData("-2 ^ 2", -4)]
    [InlineData("(-2) ^ 2", 4)]
    [InlineData("2 ^ -1", 0.5)]
    [InlineData("--x", 3)]
    [InlineData("+x - -y", 7)]
    [InlineData("10 / 4 - 1", 1.5)]
    [InlineData("8 - 3 - 2", 3)]
    [InlineData("16 / 4 / 2", 2)]
    [InlineData("sqrt(x*x + y*y)", 5)]
    [InlineData("abs(x - y)", 1)]
    [InlineData("ln(e)", 1)]
    [InlineData("log10(1000)", 3)]
    [InlineData("exp(0)", 1)]
    [InlineData("sin(0) + cos(0) + tan(0)", 1)]
    [InlineData("asin(1) * 2 - pi", 0)]
    [InlineData("acos(1) + atan(0)", 0)]
    [InlineData("min(x, y, 2)", 2)]
    [InlineData("max(x, y)", 4)]
    [InlineData("pow(x, 2)", 9)]
    [InlineData("round(2.375, 2)", 2.38)]
    [InlineData("round(-2.5)", -3)]
    [InlineData("SQRT(16) + PI - Pi", 4)]
    [InlineData(".5 + 1.5e1 + 2E-1", 15.7)]
    [InlineData("  x\t*\r\n y ", 12)]
    public void KnownResults(string formula, double expected) =>
        Eval(formula).ShouldBe(expected, 1e-9);

    [Fact]
    public void PetroleumFormulas_GiveTheTextbookValues()
    {
        // Hydrostatic pressure (bar) = 0.0981 · ρ (g/cm³) · h (m); Darcy flow q = k·A·Δp / (μ·L).
        var darcy = Formula.Parse("k * A * dp / (mu * L)", ["k", "A", "dp", "mu", "L"]);
        darcy.Evaluate(new Dictionary<string, double>(StringComparer.Ordinal) { ["k"] = 0.5, ["A"] = 10, ["dp"] = 2, ["mu"] = 1, ["L"] = 5 })
            .ShouldBe(2, 1e-12);
        Eval("0.0981 * rho * h", rho: 1.05, h: 1000).ShouldBe(103.005, 1e-9);
    }

    [Theory]
    [InlineData("1 / (x - 3)")]
    [InlineData("sqrt(-1)")]
    [InlineData("ln(0)")]
    [InlineData("10 ^ 400")]
    [InlineData("round(x, 1.5)")]
    [InlineData("round(x, 16)")]
    [InlineData("round(x, -1)")]
    [InlineData("round(1 / 0, 1)")]
    [InlineData("asin(2)")]
    public void NonFiniteResults_AreReturnedNotThrown(string formula) =>
        double.IsFinite(Eval(formula)).ShouldBeFalse();

    [Fact]
    public void UsedVariables_AreReported()
    {
        Formula.Parse("rho * 2 + rho", Vars).UsedVariables.ShouldBe(["rho"]);
        Formula.Parse("pi", Vars).UsedVariables.ShouldBeEmpty();
    }

    [Fact]
    public void Evaluate_WithoutAValueForADeclaredVariable_Throws() =>
        Should.Throw<KeyNotFoundException>(() => Formula.Parse("x", ["x"]).Evaluate(new Dictionary<string, double>(StringComparer.Ordinal)));

    [Theory]
    [InlineData(null, FormulaErrors.Empty, 0)]
    [InlineData("   ", FormulaErrors.Empty, 0)]
    [InlineData("x + z", FormulaErrors.UnknownVariable, 4)]
    [InlineData("X", FormulaErrors.UnknownVariable, 0)]
    [InlineData("foo(x)", FormulaErrors.UnknownFunction, 0)]
    [InlineData("sqrt", FormulaErrors.Invalid, 0)]
    [InlineData("sqrt(x, y)", FormulaErrors.ArgumentCount, 0)]
    [InlineData("min(x)", FormulaErrors.ArgumentCount, 0)]
    [InlineData("max(1,2,3,4,5,6,7,8,9,10,11)", FormulaErrors.ArgumentCount, 0)]
    [InlineData("x +", FormulaErrors.Invalid, 3)]
    [InlineData("x y", FormulaErrors.Invalid, 2)]
    [InlineData("(x + y", FormulaErrors.UnbalancedParentheses, 0)]
    [InlineData("sqrt(x", FormulaErrors.UnbalancedParentheses, 4)]
    [InlineData("x + y)", FormulaErrors.UnbalancedParentheses, 5)]
    [InlineData("(x y)", FormulaErrors.Invalid, 3)]
    [InlineData("x $ y", FormulaErrors.InvalidCharacter, 2)]
    [InlineData("x == y", FormulaErrors.InvalidCharacter, 2)]
    [InlineData("2x", FormulaErrors.InvalidNumber, 0)]
    [InlineData("2.5.1", FormulaErrors.InvalidNumber, 0)]
    [InlineData("1e999", FormulaErrors.InvalidNumber, 0)]
    [InlineData(".", FormulaErrors.InvalidNumber, 0)]
    [InlineData("1e", FormulaErrors.InvalidNumber, 0)]
    [InlineData("x, y", FormulaErrors.Invalid, 1)]
    [InlineData("()", FormulaErrors.Invalid, 1)]
    [InlineData("*x", FormulaErrors.Invalid, 0)]
    public void InvalidFormulas_ReportCodeAndPosition(string? formula, string code, int position)
    {
        var error = Fails(formula);
        error.Code.ShouldBe(code);
        error.Position.ShouldBe(position);
    }

    [Theory]
    [InlineData("System.IO.File.Delete(\"x\")")]
    [InlineData("System.Diagnostics.Process.Start(\"cmd\")")]
    [InlineData("while(1){}")]
    [InlineData("x; drop table Users")]
    [InlineData("eval(x)")]
    [InlineData("GetType()")]
    [InlineData("typeof(x)")]
    [InlineData("new object()")]
    [InlineData("x => x")]
    [InlineData("\"text\"")]
    [InlineData("x[0]")]
    [InlineData("１+２")]
    [InlineData("x\u0000")]
    public void MaliciousFormulas_AreRejected(string formula) => Fails(formula);

    [Fact]
    public void TenThousandNestedParentheses_AreRejectedWithoutStackOverflow()
    {
        var formula = new string('(', 10_000) + "x" + new string(')', 10_000);
        Fails(formula[..Formula.MaxLength]).Code.ShouldBe(FormulaErrors.TooDeep);
        Should.Throw<FormulaException>(() => Formula.Parse(formula, Vars)).Code.ShouldBe(FormulaErrors.TooLong);
    }

    [Fact]
    public void Limits_AreEnforced()
    {
        Fails(new string(' ', 400) + new string('x', 101)).Code.ShouldBe(FormulaErrors.TooLong);
        Fails("a" + new string('b', 40)).Code.ShouldBe(FormulaErrors.UnknownVariable);
        Fails(string.Concat(Enumerable.Repeat("-", 40)) + "x").Code.ShouldBe(FormulaErrors.TooDeep);
        // 111 + 100 + 1 = 212 nodes in 484 characters.
        var ten = "min(" + string.Join(",", Enumerable.Repeat("x", 10)) + ")";
        Fails($"max({string.Join(",", Enumerable.Repeat(ten, 10))})+max({string.Join(",", Enumerable.Repeat(ten, 9))})")
            .Code.ShouldBe(FormulaErrors.TooComplex);

        // A left-associative chain is as deep as it is long.
        Fails(string.Join("+", Enumerable.Repeat("x", 33))).Code.ShouldBe(FormulaErrors.TooDeep);

        // 32 levels of AST are fine, 33 are not.
        Formula.Parse(Nested(31), Vars).ShouldNotBeNull();
        Fails(Nested(32)).Code.ShouldBe(FormulaErrors.TooDeep);
        Formula.Parse(string.Join("+", Enumerable.Repeat("x", 32)), Vars).ShouldNotBeNull();
        Formula.Parse(Balanced(6), Vars).ShouldNotBeNull();
    }

    [Fact]
    public void TryParse_ReturnsTheProblem()
    {
        Formula.TryParse("x +", Vars, out var error).ShouldBeNull();
        error!.Code.ShouldBe(FormulaErrors.Invalid);
        Formula.TryParse("x", Vars, out error).ShouldNotBeNull();
        error.ShouldBeNull();
    }

    [Fact]
    public void ExceptionConstructors_KeepAStableCode()
    {
        new FormulaException().Code.ShouldBe(FormulaErrors.Invalid);
        new FormulaException("m", new InvalidOperationException()).Code.ShouldBe(FormulaErrors.Invalid);
    }

    /// <summary>Property: a random fully parenthesised expression evaluates to what C# computes for the same tree.</summary>
    [Fact]
    public void Property_RandomExpressions_MatchDirectComputation()
    {
        var random = new Random(20261204);
        var values = new Dictionary<string, double>(StringComparer.Ordinal) { ["rho"] = 1.3, ["h"] = 1750, ["x"] = -2.5, ["y"] = 0.75 };
        for (var i = 0; i < 2000; i++)
        {
            var (text, expected) = RandomExpression(random, values, depth: random.Next(1, 6));
            var actual = Formula.Parse(text, Vars).Evaluate(values);
            if (double.IsFinite(expected))
            {
                actual.ShouldBe(expected, Math.Max(1e-9, Math.Abs(expected) * 1e-12), text);
            }
            else
            {
                double.IsFinite(actual).ShouldBeFalse(text);
            }
        }
    }

    /// <summary>Property: spacing and redundant parentheses never change the value.</summary>
    [Fact]
    public void Property_WhitespaceAndRedundantParentheses_DoNotMatter()
    {
        var random = new Random(7);
        var values = new Dictionary<string, double>(StringComparer.Ordinal) { ["rho"] = 1.1, ["h"] = 3, ["x"] = 2, ["y"] = 5 };
        for (var i = 0; i < 500; i++)
        {
            var (text, _) = RandomExpression(random, values, depth: 3);
            var spaced = text.Replace("(", " ( ", StringComparison.Ordinal).Replace("+", " + ", StringComparison.Ordinal);
            var wrapped = "((" + text + "))";
            var a = Formula.Parse(text, Vars).Evaluate(values);
            Formula.Parse(spaced, Vars).Evaluate(values).ShouldBe(a);
            Formula.Parse(wrapped, Vars).Evaluate(values).ShouldBe(a);
        }
    }

    /// <summary>Fuzz: random character soup either parses or fails with a <see cref="FormulaException"/>, never anything else.</summary>
    [Fact]
    public void Fuzz_RandomInput_NeverCrashesTheParser()
    {
        const string alphabet = "0123456789.eE+-*/^(),  xyrhoabcsqrtminlg_$#;{}\"'\\[]=<>!&|~`@\u0000\u00e9\u0436";
        var random = new Random(42);
        var parsed = 0;
        for (var i = 0; i < 20_000; i++)
        {
            var length = random.Next(0, 60);
            var builder = new StringBuilder(length);
            for (var j = 0; j < length; j++)
            {
                builder.Append(alphabet[random.Next(alphabet.Length)]);
            }

            var formula = Formula.TryParse(builder.ToString(), Vars, out var error);
            if (formula is null)
            {
                error.ShouldNotBeNull();
                error.Position.ShouldBeInRange(0, length);
            }
            else
            {
                parsed++;
                _ = formula.Evaluate(new Dictionary<string, double>(StringComparer.Ordinal) { ["rho"] = 1, ["h"] = 2, ["x"] = 3, ["y"] = 4 });
            }
        }

        parsed.ShouldBeGreaterThan(0);
    }

    /// <summary>Fuzz: random token sequences (well-formed tokens, random grammar).</summary>
    [Fact]
    public void Fuzz_RandomTokenSequences_NeverCrashTheParser()
    {
        string[] tokens = ["x", "y", "1", "2.5", "(", ")", "+", "-", "*", "/", "^", ",", "sqrt", "min", "round", "pi", "e", "z"];
        var random = new Random(99);
        for (var i = 0; i < 20_000; i++)
        {
            var text = string.Join(" ", Enumerable.Range(0, random.Next(1, 40)).Select(_ => tokens[random.Next(tokens.Length)]));
            Formula.TryParse(text, Vars, out _);
        }
    }

    /// <summary>A balanced sum with 2^levels leaves (2^(levels+1) − 1 nodes).</summary>
    private static string Balanced(int levels) => levels == 0 ? "x" : $"({Balanced(levels - 1)}+{Balanced(levels - 1)})";

    private static string Nested(int levels)
    {
        // sqrt(sqrt(...(x)...)) has depth levels + 1.
        return string.Concat(Enumerable.Repeat("sqrt(", levels)) + "x" + new string(')', levels);
    }

    private static (string Text, double Value) RandomExpression(Random random, Dictionary<string, double> values, int depth)
    {
        if (depth == 0 || random.Next(4) == 0)
        {
            if (random.Next(2) == 0)
            {
                var name = Vars[random.Next(Vars.Length)];
                return (name, values[name]);
            }

            var number = Math.Round(random.NextDouble() * 100, random.Next(0, 4));
            return (number.ToString("R", CultureInfo.InvariantCulture), number);
        }

        var (a, va) = RandomExpression(random, values, depth - 1);
        var (b, vb) = RandomExpression(random, values, depth - 1);
        return random.Next(9) switch
        {
            0 => ($"({a} + {b})", va + vb),
            1 => ($"({a} - {b})", va - vb),
            2 => ($"({a} * {b})", va * vb),
            3 => ($"({a} / {b})", va / vb),
            4 => ($"(-{a})", -va),
            5 => ($"sqrt(abs({a}))", Math.Sqrt(Math.Abs(va))),
            6 => ($"max({a}, {b})", Math.Max(va, vb)),
            7 => ($"min({a}, {b}, 1)", Math.Min(Math.Min(va, vb), 1)),
            _ => ($"({a}) ^ 2", Math.Pow(va, 2)),
        };
    }
}
