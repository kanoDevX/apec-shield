using System.Text.RegularExpressions;
using Ganss.Xss;
using Markdig;

namespace ApecShield.Infrastructure.Compliance.Legal;

/// <summary>
/// Legal texts: Markdown → HTML (Markdig, raw HTML disabled) → HtmlSanitizer allow-list (headings, lists, tables, emphasis,
/// links to https and mailto only). Placeholders <c>{{Key}}</c> are replaced before rendering; a placeholder without a value
/// stays visible as <c>[not set: Key]</c> so a missing detail is never silently invented.
/// </summary>
internal static partial class LegalMarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().UsePipeTables().Build();
    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    public static string Render(string markdown, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(values);
        var filled = Fill(markdown, values);
        return Sanitizer.Sanitize(Markdown.ToHtml(filled, Pipeline)).Trim();
    }

    public static string Fill(string markdown, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(values);
        return Placeholder().Replace(markdown, m =>
        {
            var key = m.Groups["key"].Value;
            return values.TryGetValue(key, out var value) && value.Length > 0 ? value : $"**[not set: {key}]**";
        });
    }

    /// <summary>Placeholder names used in a text (for the Admin's checklist and tests).</summary>
    public static IReadOnlyList<string> Placeholders(string markdown) =>
        Placeholder().Matches(markdown).Select(m => m.Groups["key"].Value).Distinct(StringComparer.Ordinal).ToList();

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(
            [
                "h1", "h2", "h3", "h4", "p", "br", "hr", "strong", "em", "ul", "ol", "li", "blockquote", "code", "pre",
                "table", "thead", "tbody", "tr", "th", "td", "a",
            ], StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(["href"], StringComparer.OrdinalIgnoreCase),
            AllowedCssProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = new HashSet<string>(["https", "mailto"], StringComparer.OrdinalIgnoreCase),
            AllowedAtRules = new HashSet<AngleSharp.Css.Dom.CssRuleType>(),
            UriAttributes = new HashSet<string>(["href"], StringComparer.OrdinalIgnoreCase),
        })
        {
            KeepChildNodes = true,
        };
        return sanitizer;
    }

    [GeneratedRegex(@"\{\{(?<key>[A-Za-z][A-Za-z0-9.]{0,63})\}\}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Placeholder();
}
