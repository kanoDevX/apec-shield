using System.Globalization;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Interop.Gift;

/// <summary>APEC Shield metadata kept in GIFT comment extensions (<c>// [tag:x] [points:2] [difficulty:hard] …</c>).</summary>
internal sealed record GiftMeta(
    IReadOnlyList<string> Tags,
    decimal? Points,
    Difficulty? Difficulty,
    int? MaxWords,
    string? Unit,
    bool CaseSensitive,
    bool IgnoreDiacritics,
    bool IgnorePunctuation,
    bool TreatYoAsYe,
    bool AllOrNothing)
{
    public static GiftMeta From(IEnumerable<string> comments)
    {
        var items = GiftSyntax.Extensions(comments);
        string? Value(string key) => items.LastOrDefault(i => string.Equals(i.Key, key, StringComparison.Ordinal)).Value;
        var match = (Value("match") ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new GiftMeta(
            items.Where(i => string.Equals(i.Key, "tag", StringComparison.Ordinal) && i.Value.Length > 0).Select(i => i.Value).ToList(),
            decimal.TryParse(Value("points"), NumberStyles.Number, CultureInfo.InvariantCulture, out var points) ? points : null,
            Enum.TryParse<Difficulty>(Value("difficulty"), ignoreCase: true, out var difficulty) && Enum.IsDefined(difficulty) ? difficulty : null,
            int.TryParse(Value("maxwords"), NumberStyles.None, CultureInfo.InvariantCulture, out var words) ? words : null,
            Value("unit") is { Length: > 0 } unit ? unit : null,
            match.Contains("case", StringComparer.Ordinal),
            match.Contains("diacritics", StringComparer.Ordinal),
            match.Contains("punctuation", StringComparer.Ordinal),
            !match.Contains("noyo", StringComparer.Ordinal),
            string.Equals(Value("scoring"), "allornothing", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The comment line for a question, or <c>null</c> when everything is at its default.</summary>
    public static string? Write(PortableQuestion q, IEnumerable<string> match, bool allOrNothing, int? maxWords, string? unit)
    {
        ArgumentNullException.ThrowIfNull(q);
        var parts = new List<string>();
        parts.AddRange((q.Tags ?? []).Select(t => $"[tag:{Clean(t)}]"));
        if (q.Points != 1)
        {
            parts.Add($"[points:{q.Points.ToString("0.##", CultureInfo.InvariantCulture)}]");
        }

        if (q.Difficulty != Domain.Questions.Difficulty.Medium)
        {
            parts.Add($"[difficulty:{q.Difficulty.ToString().ToLowerInvariant()}]");
        }

        if (maxWords is { } words)
        {
            parts.Add($"[maxwords:{words.ToString(CultureInfo.InvariantCulture)}]");
        }

        if (!string.IsNullOrWhiteSpace(unit))
        {
            parts.Add($"[unit:{Clean(unit)}]");
        }

        var flags = string.Join(',', match);
        if (flags.Length > 0)
        {
            parts.Add($"[match:{flags}]");
        }

        if (allOrNothing)
        {
            parts.Add("[scoring:allornothing]");
        }

        return parts.Count == 0 ? null : "// " + string.Join(' ', parts);
    }

    private static string Clean(string value) => value.Replace('[', '(').Replace(']', ')').Replace('\n', ' ');
}
