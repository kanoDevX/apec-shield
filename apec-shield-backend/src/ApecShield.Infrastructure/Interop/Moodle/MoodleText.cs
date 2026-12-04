using System.Globalization;
using System.Net;
using System.Xml.Linq;

namespace ApecShield.Infrastructure.Interop.Moodle;

/// <summary>Text fields of Moodle XML: <c>&lt;x format="…"&gt;&lt;text&gt;…&lt;/text&gt;&lt;file …/&gt;&lt;/x&gt;</c>.</summary>
internal static class MoodleText
{
    public const string PluginFile = "@@PLUGINFILE@@/";

    /// <summary>The field as HTML; plain, Moodle-auto and Markdown texts are encoded (Markdown loses its markup).</summary>
    public static string Html(XElement? field, List<string> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        if (field is null)
        {
            return string.Empty;
        }

        var text = field.Element("text")?.Value ?? string.Empty;
        var format = ((string?)field.Attribute("format") ?? "html").Trim().ToLowerInvariant();
        switch (format)
        {
            case "html":
                return text.Trim();
            case "markdown":
                notes.Add(InteropCodes.TextFormatSimplified);
                return RichText.FromPlain(text.Trim());
            default:
                return RichText.FromPlain(text.Trim());
        }
    }

    /// <summary>Plain text of a child's <c>&lt;text&gt;</c> (names, answers of short/matching items).</summary>
    public static string Plain(XElement? field) => (field?.Element("text")?.Value ?? string.Empty).Trim();

    /// <summary>
    /// The question text without images, and its first embedded <c>@@PLUGINFILE@@</c> image as the question image.
    /// </summary>
    public static (string Html, PortableImage? Image) QuestionText(XElement question, List<string> notes)
    {
        ArgumentNullException.ThrowIfNull(question);
        var field = question.Element("questiontext");
        var html = Html(field, notes);
        var images = RichText.Images(html);
        if (images.Count == 0)
        {
            return (html, null);
        }

        if (images.Count > 1)
        {
            notes.Add(InteropCodes.ExtraImagesDropped);
        }

        var (src, alt) = images[0];
        var image = src.StartsWith(PluginFile, StringComparison.Ordinal) ? File(field!, WebUtility.UrlDecode(src[PluginFile.Length..]), alt) : null;
        if (image is null)
        {
            notes.Add(InteropCodes.ImageMissing);
        }

        return (RichText.WithoutImages(html), image);
    }

    /// <summary>Option HTML with any images removed (options cannot carry images).</summary>
    public static string Option(XElement answer, List<string> notes)
    {
        var html = Html(answer, notes);
        if (RichText.Images(html).Count == 0)
        {
            return html;
        }

        notes.Add(InteropCodes.ImagesInOptionsDropped);
        return RichText.WithoutImages(html);
    }

    public static decimal Number(string? value, decimal fallback) =>
        decimal.TryParse(value?.Trim(), NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var number)
            ? number
            : fallback;

    public static string Number(decimal value) => value.ToString("0.#######", CultureInfo.InvariantCulture);

    /// <summary>The <c>&lt;file&gt;</c> with this name (path ignored), decoded from base64.</summary>
    private static PortableImage? File(XElement field, string name, string? alt)
    {
        var fileName = Path.GetFileName(name);
        var file = field.Elements("file").FirstOrDefault(f =>
            string.Equals(Path.GetFileName((string?)f.Attribute("name") ?? string.Empty), fileName, StringComparison.Ordinal));
        if (file is null || fileName.Length == 0)
        {
            return null;
        }

        try
        {
            return new PortableImage(fileName, Convert.FromBase64String(file.Value.Trim()), alt);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
