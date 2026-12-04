using System.Globalization;
using System.Text;

namespace ApecShield.Application.Features.Export;

/// <summary>
/// Protection against CSV / formula injection (OWASP): a text cell starting with <c>=</c>, <c>+</c>,
/// <c>-</c>, <c>@</c>, a tab or a carriage return gets a leading apostrophe, so spreadsheet programs
/// show it as text instead of evaluating it (e.g. a student named <c>=HYPERLINK(...)</c>).
/// </summary>
public static class SpreadsheetText
{
    public static string Neutralise(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    /// <summary>A neutralised CSV field, quoted when it contains a separator, quote or line break.</summary>
    public static string CsvField(string? value)
    {
        var text = Neutralise(value);
        return text.AsSpan().IndexOfAny(",\"\r\n;") >= 0 ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;
    }

    /// <summary>
    /// A safe download name: <c>APEC-Shield_{title}_{yyyy-MM-dd}.{extension}</c>, keeping letters (any
    /// script), digits, '-' and '_' from the title, at most <paramref name="maxTitleLength"/> of them.
    /// </summary>
    public static string FileName(string title, DateOnly date, string extension, int maxTitleLength = 60)
    {
        ArgumentNullException.ThrowIfNull(title);
        var builder = new StringBuilder(title.Length);
        foreach (var c in title.Trim())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_')
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '_')
            {
                builder.Append('_');
            }
        }

        var safe = builder.ToString().Trim('_');
        if (safe.Length > maxTitleLength)
        {
            safe = safe[..maxTitleLength].TrimEnd('_');
        }

        var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"APEC-Shield_{(safe.Length == 0 ? "Test" : safe)}_{day}.{extension}";
    }
}
