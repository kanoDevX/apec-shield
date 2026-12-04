using System.Net;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using AngleSharp;
using AngleSharp.Html.Parser;
using AngleSharp.Xhtml;

namespace ApecShield.Infrastructure.Interop.Qti;

/// <summary>HTML ↔ QTI item body markup (XHTML elements in the QTI namespace).</summary>
internal static class QtiMarkup
{
    #pragma warning disable S5332 // XML namespace and template URIs are identifiers, never fetched
    public static readonly XNamespace Ns = "http://www.imsglobal.org/xsd/imsqti_v2p1";
    #pragma warning restore S5332

    private static readonly string[] VoidElements = ["img", "br", "hr"];

    /// <summary>
    /// Children of a <c>&lt;div&gt;</c> holding the HTML as XHTML in the QTI namespace; <paramref name="replace"/>
    /// may substitute text markers (like <c>[[b1]]</c>) with XML snippets after conversion.
    /// </summary>
    public static XElement Div(string html, Func<string, string>? replace = null)
    {
        ArgumentNullException.ThrowIfNull(html);
        var document = new HtmlParser().ParseDocument("<body>" + html + "</body>");
        var xhtml = string.Concat(document.Body!.ChildNodes.Select(n => n.ToHtml(XhtmlMarkupFormatter.Instance)));
        xhtml = replace?.Invoke(xhtml) ?? xhtml;
        try
        {
            return XElement.Parse($"<div xmlns=\"{Ns.NamespaceName}\">{xhtml}</div>", LoadOptions.None);
        }
        catch (XmlException)
        {
            // Should not happen for formatter output; fall back to the visible text.
            return new XElement(Ns + "div", RichText.ToPlainText(html));
        }
    }

    /// <summary>
    /// HTML of an element's content with namespaces dropped. <paramref name="replace"/> returns the HTML to emit in
    /// place of an element (empty to skip it), or <c>null</c> to serialise it normally.
    /// </summary>
    public static string InnerHtml(XElement element, Func<XElement, string?> replace)
    {
        ArgumentNullException.ThrowIfNull(element);
        var builder = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            Write(node, builder, replace);
        }

        return builder.ToString().Trim();
    }

    private static void Write(XNode node, StringBuilder builder, Func<XElement, string?> replace)
    {
        if (node is XText text)
        {
            builder.Append(WebUtility.HtmlEncode(text.Value));
            return;
        }

        if (node is not XElement element)
        {
            return;
        }

        if (replace(element) is { } replacement)
        {
            builder.Append(replacement);
            return;
        }

        var name = element.Name.LocalName;
        builder.Append('<').Append(name);
        foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
        {
            builder.Append(' ').Append(attribute.Name.LocalName).Append("=\"").Append(WebUtility.HtmlEncode(attribute.Value)).Append('"');
        }

        builder.Append('>');
        if (VoidElements.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var child in element.Nodes())
        {
            Write(child, builder, replace);
        }

        builder.Append("</").Append(name).Append('>');
    }
}
