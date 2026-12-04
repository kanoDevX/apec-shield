using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Moodle;

/// <summary>
/// Moodle <c>calculated</c> / <c>calculatedsimple</c> ⇄ <see cref="CalculatedKey"/> (BE11). Moodle draws each wildcard
/// uniformly between minimum and maximum with N decimals; that becomes a variable with step 10^-N. The formula's
/// <c>{a}</c> placeholders become plain names, <c>log()</c> (natural in Moodle) becomes <c>ln()</c>, <c>pi()</c> becomes
/// <c>pi</c>. Placeholders in the question text are the same in both systems.
/// </summary>
internal static partial class MoodleCalculated
{
    /// <summary>Dataset items written per wildcard on export (Moodle needs some to run the question).</summary>
    private const int ExportItems = 10;

    /// <summary>Moodle's syntax for <see cref="Formula.ToText"/>.</summary>
    private static readonly FormulaSyntax MoodleSyntax = new(
        v => "{" + v + "}",
        f => string.Equals(f, "ln", StringComparison.Ordinal) ? "log" : f,
        c => string.Equals(c, "pi", StringComparison.Ordinal) ? "pi()" : "exp(1)",
        PowerAsFunction: true);

    /// <summary>The converted question, or the reason it cannot be imported.</summary>
    public static (PortableQuestion? Question, string? Reason) Read(XElement question, PortableQuestion common, List<string> notes)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(common);
        if (common.Text.Contains("{=", StringComparison.Ordinal))
        {
            return (null, InteropCodes.CalculatedTextFormula);
        }

        var answers = question.Elements("answer")
            .Select(a => (Element: a, Fraction: MoodleText.Number((string?)a.Attribute("fraction"), 0)))
            .ToList();
        var correct = answers.FirstOrDefault(a => a.Fraction >= 100).Element;
        if (correct is null)
        {
            return (null, InteropCodes.ParseError);
        }

        if (answers.Count(a => a.Fraction > 0) > 1)
        {
            notes.Add(InteropCodes.PartialCreditDropped);
        }

        var variables = question.Element("dataset_definitions")?.Elements("dataset_definition")
            .Select(d => Variable(d, notes))
            .ToList() ?? [];
        var key = new CalculatedKey(variables, FromMoodle(MoodleText.Plain(correct)), Tolerance(correct, notes),
            AnswerDecimals(correct, notes), Unit(question, notes));
        return key.Validate(QuestionType.Calculated) is { } problem
            ? (null, problem)
            : (common with { Type = QuestionType.Calculated, AnswerKey = key }, null);
    }

    public static IEnumerable<XElement> Write(CalculatedKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Elements(key);
    }

    private static IEnumerable<XElement> Elements(CalculatedKey key)
    {
        var answer = new XElement("answer", new XAttribute("fraction", "100"),
            new XElement("text", key.Compile().ToText(MoodleSyntax)),
            new XElement("tolerance", MoodleText.Number(key.Tolerance.Value)),
            new XElement("tolerancetype", key.Tolerance.Type == ToleranceType.Relative ? "1" : "2"),
            new XElement("correctanswerformat", "1"),
            new XElement("correctanswerlength", key.AnswerDecimals.ToString(CultureInfo.InvariantCulture)),
            new XElement("feedback", new XElement("text", string.Empty)));
        yield return new XElement("synchronize", "0");
        yield return new XElement("single", "0");
        yield return new XElement("answernumbering", "abc");
        yield return new XElement("shuffleanswers", "0");
        yield return answer;
        if (!string.IsNullOrWhiteSpace(key.Unit))
        {
            yield return new XElement("units", new XElement("unit", new XElement("multiplier", "1"), new XElement("unit_name", key.Unit)));
            yield return new XElement("unitgradingtype", "0");
            yield return new XElement("showunits", "3");
        }

        yield return new XElement("dataset_definitions", key.Variables.Select(Dataset));
    }

    private static XElement Dataset(CalculatedVariable variable)
    {
        var items = Enumerable.Range(1, ExportItems)
            .Select(i => new XElement("dataset_item",
                new XElement("number", i.ToString(CultureInfo.InvariantCulture)),
                new XElement("value", MoodleText.Number(CalculatedSampler.Draw(variable, RandomNumberGenerator.GetInt32)))));
        return new XElement("dataset_definition",
            new XElement("status", new XElement("text", "private")),
            new XElement("name", new XElement("text", variable.Name)),
            new XElement("type", "calculated"),
            new XElement("distribution", new XElement("text", "uniform")),
            new XElement("minimum", new XElement("text", MoodleText.Number(variable.Min))),
            new XElement("maximum", new XElement("text", MoodleText.Number(variable.Max))),
            new XElement("decimals", new XElement("text", variable.Decimals.ToString(CultureInfo.InvariantCulture))),
            new XElement("itemcount", ExportItems.ToString(CultureInfo.InvariantCulture)),
            new XElement("dataset_items", items),
            new XElement("number_of_items", ExportItems.ToString(CultureInfo.InvariantCulture)));
    }

    private static CalculatedVariable Variable(XElement dataset, List<string> notes)
    {
        if (string.Equals(MoodleText.Plain(dataset.Element("status")), "shared", StringComparison.OrdinalIgnoreCase))
        {
            notes.Add(InteropCodes.SharedDatasetAsPrivate);
        }

        if (!string.Equals(MoodleText.Plain(dataset.Element("distribution")), "uniform", StringComparison.OrdinalIgnoreCase))
        {
            notes.Add(InteropCodes.DistributionSimplified);
        }

        var decimals = (int)MoodleText.Number(MoodleText.Plain(dataset.Element("decimals")), 0);
        if (decimals > CalculatedKey.MaxDecimals)
        {
            notes.Add(InteropCodes.DecimalsLimited);
        }

        decimals = Math.Clamp(decimals, 0, CalculatedKey.MaxDecimals);
        var min = MoodleText.Number(MoodleText.Plain(dataset.Element("minimum")), 0);
        var max = MoodleText.Number(MoodleText.Plain(dataset.Element("maximum")), 0);
        var step = 1m / (decimal)Math.Pow(10, decimals);

        // Bounds on the grid of the step, so every drawn value has the declared decimals.
        return new CalculatedVariable(MoodleText.Plain(dataset.Element("name")),
            Math.Round(Math.Min(min, max), decimals, MidpointRounding.AwayFromZero),
            Math.Round(Math.Max(min, max), decimals, MidpointRounding.AwayFromZero), step, decimals);
    }

    private static CalculatedTolerance Tolerance(XElement answer, List<string> notes)
    {
        var value = Math.Abs(MoodleText.Number(answer.Element("tolerance")?.Value, 0));
        switch (answer.Element("tolerancetype")?.Value.Trim())
        {
            case "2":
                return new CalculatedTolerance(ToleranceType.Absolute, value);
            case "3":
                notes.Add(InteropCodes.GeometricToleranceAsRelative);
                return new CalculatedTolerance(ToleranceType.Relative, value);
            default:
                return new CalculatedTolerance(ToleranceType.Relative, value);
        }
    }

    private static int AnswerDecimals(XElement answer, List<string> notes)
    {
        if (string.Equals(answer.Element("correctanswerformat")?.Value.Trim(), "2", StringComparison.Ordinal))
        {
            notes.Add(InteropCodes.SignificantFiguresAsDecimals);
        }

        return Math.Clamp((int)MoodleText.Number(answer.Element("correctanswerlength")?.Value, 2), 0, CalculatedKey.MaxAnswerDecimals);
    }

    private static string? Unit(XElement question, List<string> notes)
    {
        var units = question.Element("units")?.Elements("unit").ToList() ?? [];
        if (units.Count > 1)
        {
            notes.Add(InteropCodes.UnitsSimplified);
        }

        return units.Select(u => (u.Element("unit_name")?.Value ?? string.Empty).Trim()).FirstOrDefault(u => u.Length > 0);
    }

    /// <summary>Moodle formula → our syntax. Functions Moodle has and we do not stay as they are and fail validation.</summary>
    public static string FromMoodle(string formula)
    {
        var plain = Placeholder().Replace(formula, m => m.Groups["name"].Value);
        plain = PiCall().Replace(plain, "pi");
        plain = NaturalLog().Replace(plain, "ln(");
        return plain.Replace("**", "^", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\{(?<name>[^{}=\s]{1,32})\}", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\bpi\s*\(\s*\)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex PiCall();

    [GeneratedRegex(@"\blog\s*\(", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex NaturalLog();
}
