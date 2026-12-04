using System.Globalization;
using System.Text.RegularExpressions;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Domain.Questions.Calculated;

/// <summary>
/// Number formatting of calculated questions: placeholders <c>{name}</c> in the question text become the attempt's
/// values in the test language's format (decimal comma for Russian and Kazakh, point for English, no grouping), and
/// students may type either separator.
/// </summary>
public static partial class CalculatedText
{
    private const int MaxAnswerLength = 40;

    private static readonly NumberFormatInfo Point = NumberFormatInfo.InvariantInfo;

    private static readonly NumberFormatInfo Comma = new() { NumberDecimalSeparator = ",", NegativeSign = "-" };

    public static NumberFormatInfo FormatFor(ContentLanguage language) => language == ContentLanguage.En ? Point : Comma;

    /// <summary>Replaces <c>{name}</c> of the key's variables; other braces are left as they are.</summary>
    public static string Substitute(string text, CalculatedKey key, IReadOnlyDictionary<string, decimal> values, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(values);
        var decimals = key.Variables.ToDictionary(v => v.Name, v => v.Decimals, StringComparer.Ordinal);
        var format = FormatFor(language);
        return Placeholder().Replace(text, match =>
        {
            var name = match.Groups["name"].Value;
            return decimals.TryGetValue(name, out var places) && values.TryGetValue(name, out var value)
                ? value.ToString("F" + places.ToString(CultureInfo.InvariantCulture), format)
                : match.Value;
        });
    }

    /// <summary>The expected answer rounded to the key's answer decimals, e.g. <c>12,35</c>.</summary>
    public static string FormatAnswer(double expected, int decimals, ContentLanguage language) =>
        Math.Round(expected, Math.Clamp(decimals, 0, 15), MidpointRounding.AwayFromZero)
            .ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), FormatFor(language));

    /// <summary>
    /// Reads a student's number: <c>,</c> or <c>.</c> as the decimal separator (not both), spaces as digit grouping,
    /// an optional sign and exponent. Rejects anything else, NaN and ∞.
    /// </summary>
    public static bool TryParseAnswer(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxAnswerLength)
        {
            return false;
        }

        var compact = text.Trim().Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("\u00A0", string.Empty, StringComparison.Ordinal)
            .Replace("\u202F", string.Empty, StringComparison.Ordinal)
            .Replace('\u2212', '-');
        if (compact.Contains(',', StringComparison.Ordinal) && compact.Contains('.', StringComparison.Ordinal))
        {
            return false;
        }

        compact = compact.Replace(',', '.');
        return AnswerPattern().IsMatch(compact)
            && double.TryParse(compact, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value);
    }

    [GeneratedRegex(@"\{(?<name>[A-Za-z_][A-Za-z0-9_]{0,15})\}", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^[+-]?([0-9]+\.?[0-9]*|\.[0-9]+)([eE][+-]?[0-9]{1,3})?$", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex AnswerPattern();
}
