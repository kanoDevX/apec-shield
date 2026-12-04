using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using ApecShield.Application.Features.Interop;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Interop.Qti;

/// <summary>
/// QTI 2.1: a content package (zip with <c>imsmanifest.xml</c>, item files and images) or a single item XML.
/// Every XML file goes through <see cref="SafeXml"/>; image paths resolve inside the package only.
/// </summary>
internal sealed class Qti21Converter : IQuestionFormatConverter
{
    private const string Manifest = "imsmanifest.xml";
    #pragma warning disable S5332 // XML namespace and template URIs are identifiers, never fetched
    private static readonly XNamespace Cp = "http://www.imsglobal.org/xsd/imscp_v1p1";
    #pragma warning restore S5332

    public QuestionFormat Format => QuestionFormat.Qti21;

    public bool CanExport => true;

    public string ContentType => "application/zip";

    public string FileExtension => ".qti.zip";

    public IReadOnlyList<ParsedItem> Parse(ReadOnlyMemory<byte> file)
    {
        if (!SafeZip.IsZip(file.Span))
        {
            var root = SafeXml.Load(file).Root;
            return root is not null && IsItem(root)
                ? [QtiReader.Read(root, _ => null)]
                : throw new InteropFormatException(InteropCodes.FileInvalid, "Not a QTI 2.1 item or package.");
        }

        var entries = SafeZip.Read(file);
        var items = new List<ParsedItem>();
        foreach (var path in ItemPaths(entries))
        {
            var root = entries.TryGetValue(path, out var bytes) ? SafeXml.Load(bytes).Root : null;
            if (root is null || !IsItem(root))
            {
                items.Add(ParsedItem.Unsupported(path, InteropCodes.ParseError));
                continue;
            }

            var folder = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? string.Empty;
            items.Add(QtiReader.Read(root, src => Image(entries, folder, src)));
        }

        return items;
    }

    public ExportResult Export(IReadOnlyList<PortableQuestion> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);
        var resources = new XElement(Cp + "resources");
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var i = -1;

            // Calculated questions need QTI template processing that no common importer handles; they are skipped.
            foreach (var q in questions.Where(q => q.Type != QuestionType.Calculated))
            {
                i++;
                var id = $"ITEM_{i + 1:D4}";
                var href = $"item_{i + 1:D4}.xml";
                var resource = new XElement(Cp + "resource", new XAttribute("identifier", "RES_" + id),
                    new XAttribute("type", "imsqti_item_xmlv2p1"), new XAttribute("href", href), new XElement(Cp + "file", new XAttribute("href", href)));
                string? image = null;
                if (q.Image is { } picture)
                {
                    image = $"images/{i + 1:D4}{Path.GetExtension(picture.FileName)}";
                    Add(zip, image, picture.Bytes);
                    resource.Add(new XElement(Cp + "file", new XAttribute("href", image)));
                }

                Add(zip, href, Bytes(QtiWriter.Item(q, id, image)));
                resources.Add(resource);
            }

            var manifest = new XElement(Cp + "manifest", new XAttribute("identifier", "MANIFEST_APEC_SHIELD"),
                new XElement(Cp + "metadata", new XElement(Cp + "schema", "QTIv2.1 Package"), new XElement(Cp + "schemaversion", "1.0.0")),
                new XElement(Cp + "organizations"), resources);
            Add(zip, Manifest, Bytes(new XDocument(new XDeclaration("1.0", "UTF-8", null), manifest)));
        }

        return new ExportResult(buffer.ToArray(), questions.Count(q => q.Type == QuestionType.Calculated));
    }

    private static List<string> ItemPaths(Dictionary<string, byte[]> entries)
    {
        if (!entries.TryGetValue(Manifest, out var manifest))
        {
            return entries.Keys.Where(k => k.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToList();
        }

        var root = SafeXml.Load(manifest).Root;
        return root?.Descendants()
            .Where(e => string.Equals(e.Name.LocalName, "resource", StringComparison.Ordinal)
                        && ((string?)e.Attribute("type") ?? string.Empty).StartsWith("imsqti_item_xmlv2p", StringComparison.Ordinal))
            .Select(e => SafeZip.Normalize((string?)e.Attribute("href") ?? string.Empty))
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];
    }

    private static PortableImage? Image(Dictionary<string, byte[]> entries, string folder, string src)
    {
        if (src.Contains(':', StringComparison.Ordinal))
        {
            return null; // absolute URLs and data: URIs are not followed
        }

        var path = SafeZip.Normalize(folder.Length == 0 ? Uri.UnescapeDataString(src) : folder + "/" + Uri.UnescapeDataString(src));
        return entries.TryGetValue(path, out var bytes) ? new PortableImage(Path.GetFileName(path), bytes, null) : null;
    }

    private static bool IsItem(XElement root) => string.Equals(root.Name.LocalName, "assessmentItem", StringComparison.Ordinal);

    private static byte[] Bytes(XDocument document)
    {
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
        {
            document.Save(writer);
        }

        return stream.ToArray();
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes);
    }
}
