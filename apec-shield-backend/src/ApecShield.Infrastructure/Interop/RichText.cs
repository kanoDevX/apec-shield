using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ApecShield.Infrastructure.Interop;

/// <summary>Plain text ↔ HTML for the plain-text formats, image tags and text decoding.</summary>
internal static partial class RichText
{
    /// <summary>Encodes plain text as HTML; line breaks become <c>&lt;br&gt;</c>.</summary>
    public static string FromPlain(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(WebUtility.HtmlEncode);
        return string.Join("<br>", lines);
    }

    /// <summary>
    /// The plain text of HTML that is just encoded text with <c>&lt;br&gt;</c> line breaks (what <see cref="FromPlain"/>
    /// produces), or <c>null</c> when the HTML has real markup.
    /// </summary>
    public static string? AsPlain(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var withBreaks = BreakTag().Replace(html, "\n");
        if (withBreaks.Contains('<', StringComparison.Ordinal) || withBreaks.Contains('>', StringComparison.Ordinal))
        {
            return null;
        }

        var plain = WebUtility.HtmlDecode(withBreaks);
        return string.Equals(FromPlain(plain), BreakTag().Replace(html, "<br>"), StringComparison.Ordinal) ? plain : null;
    }

    /// <summary>The <c>src</c> and <c>alt</c> of every <c>&lt;img&gt;</c> tag, in order.</summary>
    public static IReadOnlyList<(string Src, string? Alt)> Images(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        return ImageTag().Matches(html)
            .Select(m => (Attribute(m.Value, "src") ?? string.Empty, Attribute(m.Value, "alt")))
            .Where(i => i.Item1.Length > 0)
            .ToList();
    }

    /// <summary>Visible text of HTML: tags removed, line breaks kept, entities decoded, whitespace collapsed per line.</summary>
    public static string ToPlainText(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        var text = WebUtility.HtmlDecode(AnyTag().Replace(BlockEnd().Replace(html, "\n"), string.Empty));
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Select(l => string.Join(' ', l.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(l => l.Length > 0);
        return string.Join('\n', lines);
    }

    /// <summary>The HTML without <c>&lt;img&gt;</c> tags and without the paragraphs that held only an image.</summary>
    public static string WithoutImages(string html)
    {
        ArgumentNullException.ThrowIfNull(html);
        return EmptyParagraph().Replace(ImageTag().Replace(html, string.Empty), string.Empty).Trim();
    }

    /// <summary>Strict UTF-8 (BOM optional) or UTF-16 with BOM; anything else is an encoding error.</summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        Encoding encoding = bytes switch
        {
            [0xFF, 0xFE, ..] => new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true),
            [0xFE, 0xFF, ..] => new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true),
            _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
        };
        try
        {
            var text = encoding.GetString(bytes);
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (DecoderFallbackException ex)
        {
            throw new InteropFormatException(InteropCodes.EncodingInvalid, "Save the file as UTF-8 text.", ex);
        }
    }

    private static string? Attribute(string tag, string name)
    {
        var match = AttributePattern().Matches(tag).FirstOrDefault(m => string.Equals(m.Groups["name"].Value, name, StringComparison.OrdinalIgnoreCase));
        return match is null ? null : WebUtility.HtmlDecode(match.Groups["value"].Value);
    }

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex BreakTag();

    [GeneratedRegex(@"<br\s*/?>|</(p|div|li|h[1-6]|tr)>", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex BlockEnd();

    [GeneratedRegex(@"<p>(\s|&nbsp;|<br\s*/?>)*</p>", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex EmptyParagraph();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, 1000)]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"<img\b[^>]*>", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex ImageTag();

    [GeneratedRegex("""(?<name>[a-zA-Z-]+)\s*=\s*["'](?<value>[^"']*)["']""", RegexOptions.None, 1000)]
    private static partial Regex AttributePattern();
}
