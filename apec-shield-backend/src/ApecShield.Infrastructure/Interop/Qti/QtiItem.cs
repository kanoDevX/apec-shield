using System.Globalization;
using System.Xml.Linq;

namespace ApecShield.Infrastructure.Interop.Qti;

/// <summary>Namespace-agnostic view of a QTI 2.1 <c>assessmentItem</c>: declarations, body and points.</summary>
internal sealed class QtiItem
{
    private readonly Dictionary<string, XElement> _responses;

    public QtiItem(XElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        Root = root;
        Title = NullIfEmpty((string?)root.Attribute("title"));
        Body = Child(root, "itemBody");
        _responses = Children(root, "responseDeclaration")
            .GroupBy(r => (string?)r.Attribute("identifier") ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
    }

    public XElement Root { get; }

    public string? Title { get; }

    public XElement? Body { get; }

    /// <summary>MAXSCORE's default value, else the sum of the mappings' upper bounds, else 1.</summary>
    public decimal Points
    {
        get
        {
            var max = Children(Root, "outcomeDeclaration")
                .FirstOrDefault(o => string.Equals((string?)o.Attribute("identifier"), "MAXSCORE", StringComparison.Ordinal));
            var value = max is null ? null : Child(Child(max, "defaultValue"), "value")?.Value;
            return decimal.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var points) && points > 0 ? points : 1;
        }
    }

    public static IEnumerable<XElement> Children(XElement? element, string name) =>
        element?.Elements().Where(e => string.Equals(e.Name.LocalName, name, StringComparison.Ordinal)) ?? [];

    public static XElement? Child(XElement? element, string name) => Children(element, name).FirstOrDefault();

    public static IEnumerable<XElement> Descendants(XElement? element, string name) =>
        element?.Descendants().Where(e => string.Equals(e.Name.LocalName, name, StringComparison.Ordinal)) ?? [];

    public XElement? Response(XElement interaction) =>
        _responses.GetValueOrDefault((string?)interaction.Attribute("responseIdentifier") ?? string.Empty);

    /// <summary>Values of <c>correctResponse</c>, in order.</summary>
    public static List<string> Correct(XElement? response) =>
        Children(Child(response, "correctResponse"), "value").Select(v => v.Value.Trim()).ToList();

    /// <summary>Mapping keys with a positive value and whether any of them is case sensitive.</summary>
    public static (List<string> Keys, bool CaseSensitive) Mapped(XElement? response)
    {
        var entries = Children(Child(response, "mapping"), "mapEntry")
            .Where(e => decimal.TryParse((string?)e.Attribute("mappedValue"), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0)
            .ToList();
        var keys = entries.Select(e => ((string?)e.Attribute("mapKey") ?? string.Empty).Trim()).Where(k => k.Length > 0).ToList();
        var caseSensitive = entries.Exists(e => string.Equals((string?)e.Attribute("caseSensitive"), "true", StringComparison.OrdinalIgnoreCase));
        return (keys, caseSensitive);
    }

    /// <summary>The absolute tolerance of an <c>&lt;equal&gt;</c> test in the response processing, or 0.</summary>
    public decimal Tolerance()
    {
        var equal = Descendants(Child(Root, "responseProcessing"), "equal").FirstOrDefault();
        var first = ((string?)equal?.Attribute("tolerance") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.Equals((string?)equal?.Attribute("toleranceMode"), "absolute", StringComparison.Ordinal)
               && decimal.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var tolerance)
            ? Math.Abs(tolerance)
            : 0;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
