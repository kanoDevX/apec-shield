using AngleSharp.Html.Parser;
using ApecShield.Application.Common.Text;
using Ganss.Xss;

namespace ApecShield.Infrastructure.Content;

/// <summary>
/// HtmlSanitizer allow-list for question content: formatting, lists, tables, code and
/// <c>&lt;span class="math"&gt;</c>. No styles, no URLs, no images (images only via <c>ImageFileId</c>).
/// </summary>
internal sealed class HtmlRichTextSanitizer : IRichTextSanitizer
{
    private const string MathClass = "math";

    private static readonly string[] AllowedTags =
    [
        "p", "br", "b", "strong", "i", "em", "u", "sub", "sup", "ul", "ol", "li", "code", "pre",
        "table", "thead", "tbody", "tr", "th", "td", "span",
    ];

    /// <summary>Elements whose content is code or embedded documents: dropped with their content.</summary>
    private static readonly HashSet<string> DropWithContent = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "template", "noscript", "iframe", "object", "embed", "svg", "math", "textarea", "select",
    };

    private readonly HtmlSanitizer _rich = CreateRich();
    private readonly HtmlParser _parser = new();

    public string Sanitize(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        return _rich.Sanitize(html).Trim();
    }

    public string ToPlainText(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var document = _parser.ParseDocument($"<body>{html}</body>");
        foreach (var element in document.Body!.QuerySelectorAll(string.Join(',', DropWithContent)).ToList())
        {
            element.Remove();
        }

        return document.Body.TextContent.Trim();
    }

    private static HtmlSanitizer CreateRich()
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(AllowedTags, StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(["class", "colspan", "rowspan"], StringComparer.OrdinalIgnoreCase),
            AllowedCssProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            AllowedAtRules = new HashSet<AngleSharp.Css.Dom.CssRuleType>(),
            UriAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        })
        {
            KeepChildNodes = true, // pasted <div>/<font> markup keeps its text
        };

        sanitizer.RemovingTag += (_, e) =>
        {
            if (DropWithContent.Contains(e.Tag.LocalName))
            {
                e.Tag.TextContent = string.Empty;
            }
        };

        sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is AngleSharp.Dom.IElement element && element.HasAttribute("class")
                && !(string.Equals(element.LocalName, "span", StringComparison.Ordinal) && string.Equals(element.GetAttribute("class"), MathClass, StringComparison.Ordinal)))
            {
                element.RemoveAttribute("class");
            }
        };

        return sanitizer;
    }
}
