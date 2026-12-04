using System.Text;
using System.Xml;
using System.Xml.Linq;
using ApecShield.Application.Features.Interop;

namespace ApecShield.Infrastructure.Interop.Moodle;

/// <summary>
/// Moodle XML (<c>&lt;quiz&gt;</c>). Category records (<c>$course$/top/A/B</c>) set the category of the questions that
/// follow; the context prefix, <c>top</c> and Moodle's "Default for …" level are dropped.
/// </summary>
internal sealed class MoodleXmlConverter : IQuestionFormatConverter
{
    public QuestionFormat Format => QuestionFormat.MoodleXml;

    public bool CanExport => true;

    public string ContentType => "application/xml";

    public string FileExtension => ".xml";

    public IReadOnlyList<ParsedItem> Parse(ReadOnlyMemory<byte> file)
    {
        var root = SafeXml.Load(file).Root;
        if (root is null || !string.Equals(root.Name.LocalName, "quiz", StringComparison.Ordinal))
        {
            throw new InteropFormatException(InteropCodes.FileInvalid, "Not a Moodle XML file (no <quiz> root).");
        }

        var items = new List<ParsedItem>();
        string? category = null;
        foreach (var question in root.Elements("question"))
        {
            if (string.Equals((string?)question.Attribute("type"), "category", StringComparison.Ordinal))
            {
                category = CategoryPath(MoodleText.Plain(question.Element("category")));
                continue;
            }

            items.Add(MoodleReader.Read(question, category));
        }

        return items;
    }

    public ExportResult Export(IReadOnlyList<PortableQuestion> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);
        var quiz = new XElement("quiz");
        string? category = null;
        for (var i = 0; i < questions.Count; i++)
        {
            var path = questions[i].CategoryPath ?? string.Empty;
            if (!string.Equals(path, category, StringComparison.Ordinal))
            {
                quiz.Add(MoodleWriter.Category(path));
                category = path;
            }

            quiz.Add(MoodleWriter.Question(questions[i], i));
        }

        using var buffer = new MemoryStream();
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
        using (var writer = XmlWriter.Create(buffer, settings))
        {
            new XDocument(new XDeclaration("1.0", "UTF-8", null), quiz).Save(writer);
        }

        return new ExportResult(buffer.ToArray(), 0);
    }

    /// <summary><c>$course$/top/Default for X/Drilling/Wells</c> → <c>Drilling/Wells</c>; <c>//</c> is a literal slash.</summary>
    internal static string? CategoryPath(string raw)
    {
        var parts = raw.Replace("//", "\u0001", StringComparison.Ordinal)
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Replace('\u0001', '-'))
            .ToList();
        if (parts.Count > 0 && parts[0].StartsWith('$') && parts[0].EndsWith('$'))
        {
            parts.RemoveAt(0);
        }

        if (parts.Count > 0 && string.Equals(parts[0], "top", StringComparison.OrdinalIgnoreCase))
        {
            parts.RemoveAt(0);
        }

        if (parts.Count > 0 && (parts[0].StartsWith("Default for ", StringComparison.OrdinalIgnoreCase)
                                || parts[0].StartsWith("По умолчанию для ", StringComparison.OrdinalIgnoreCase)))
        {
            parts.RemoveAt(0);
        }

        return parts.Count == 0 ? null : string.Join('/', parts);
    }
}
