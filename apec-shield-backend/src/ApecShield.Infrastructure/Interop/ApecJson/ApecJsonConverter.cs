using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApecShield.Application.Features.Interop;
using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Interop.ApecJson;

/// <summary>
/// The native, lossless format: a JSON document (<c>.asq.json</c>), or a zip holding <c>questions.asq.json</c> and
/// the images it references under <c>images/</c>.
/// </summary>
internal sealed class ApecJsonConverter : IQuestionFormatConverter
{
    public const string DocumentEntry = "questions.asq.json";

    private static readonly JsonSerializerOptions Json = CreateOptions();

    public QuestionFormat Format => QuestionFormat.ApecJson;

    public bool CanExport => true;

    public string ContentType => "application/json";

    public string FileExtension => ".asq.json";

    public IReadOnlyList<ParsedItem> Parse(ReadOnlyMemory<byte> file)
    {
        var entries = SafeZip.IsZip(file.Span) ? SafeZip.Read(file) : null;
        var json = entries is null
            ? file
            : entries.FirstOrDefault(e => e.Key.EndsWith(".asq.json", StringComparison.OrdinalIgnoreCase)).Value
              ?? throw new InteropFormatException(InteropCodes.FileInvalid, $"The archive has no {DocumentEntry}.");

        ApecJsonDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<ApecJsonDocument>(RichText.Decode(json.Span), Json);
        }
        catch (JsonException ex)
        {
            throw new InteropFormatException(InteropCodes.FileInvalid, "The JSON does not match the APEC Shield question format.", ex);
        }

        if (document is null || !string.Equals(document.Format, ApecJsonDocument.FormatName, StringComparison.Ordinal)
            || document.Version != ApecJsonDocument.CurrentVersion || document.Questions is null)
        {
            throw new InteropFormatException(InteropCodes.FileInvalid, "Not an APEC Shield question file (format/version).");
        }

        return document.Questions.Select(q => ToItem(q, entries)).ToList();
    }

    public ExportResult Export(IReadOnlyList<PortableQuestion> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);
        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var items = questions.Select((q, i) => ToJson(q, i, images)).ToList();
        var document = JsonSerializer.SerializeToUtf8Bytes(
            new ApecJsonDocument(ApecJsonDocument.FormatName, ApecJsonDocument.CurrentVersion, items), Json);
        if (images.Count == 0)
        {
            return new ExportResult(document, 0);
        }

        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, DocumentEntry, document);
            foreach (var (name, bytes) in images)
            {
                Add(zip, name, bytes);
            }
        }

        return new ExportResult(buffer.ToArray(), 0, ".asq.zip", "application/zip");
    }

    private static ParsedItem ToItem(ApecJsonQuestion q, Dictionary<string, byte[]>? entries)
    {
        if (q is null || string.IsNullOrWhiteSpace(q.Text))
        {
            return ParsedItem.Unsupported(q?.Title, InteropCodes.ParseError);
        }

        var notes = new List<string>();
        PortableImage? image = null;
        if (q.Image is { } reference)
        {
            if (entries is not null && entries.TryGetValue(SafeZip.Normalize(reference.File), out var bytes))
            {
                image = new PortableImage(Path.GetFileName(reference.File), bytes, reference.AltText);
            }
            else
            {
                notes.Add(InteropCodes.ImageMissing);
            }
        }

        return ParsedItem.Converted(new PortableQuestion(q.Type, q.Text, q.Points, q.Difficulty, q.Options, q.AnswerKey, q.Explanation,
            q.Tags, q.Category, image, q.Title, q.TimeLimitSeconds), notes);
    }

    private static ApecJsonQuestion ToJson(PortableQuestion q, int index, Dictionary<string, byte[]> images)
    {
        ApecJsonImage? image = null;
        if (q.Image is { } portable)
        {
            var name = $"images/{index + 1:D4}{Path.GetExtension(portable.FileName)}";
            images[name] = portable.Bytes;
            image = new ApecJsonImage(name, portable.AltText);
        }

        return new ApecJsonQuestion(q.Type, q.Text, q.Points, q.Difficulty, q.Options, q.AnswerKey, q.Explanation, q.Tags,
            q.CategoryPath, image, q.Title, q.TimeLimitSeconds);
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(DomainJson.Options) { WriteIndented = true, MaxDepth = 16 };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
