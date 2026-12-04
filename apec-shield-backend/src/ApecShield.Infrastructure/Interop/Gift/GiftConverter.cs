using System.Text;
using ApecShield.Application.Features.Interop;
using ApecShield.Infrastructure.Interop.Moodle;

namespace ApecShield.Infrastructure.Interop.Gift;

/// <summary>
/// GIFT text. <c>$CATEGORY: $course$/top/A/B</c> blocks set the category of the questions that follow. Export is
/// lossless for what GIFT can express (metadata goes into <c>// [key:value]</c> comment extensions).
/// </summary>
internal sealed class GiftConverter : IQuestionFormatConverter
{
    private const string CategoryPrefix = "$CATEGORY:";

    public QuestionFormat Format => QuestionFormat.Gift;

    public bool CanExport => true;

    public string ContentType => "text/plain; charset=utf-8";

    public string FileExtension => ".gift.txt";

    public IReadOnlyList<ParsedItem> Parse(ReadOnlyMemory<byte> file)
    {
        var items = new List<ParsedItem>();
        string? category = null;
        foreach (var (body, comments) in GiftSyntax.Blocks(RichText.Decode(file.Span)))
        {
            if (body.StartsWith(CategoryPrefix, StringComparison.OrdinalIgnoreCase))
            {
                category = MoodleXmlConverter.CategoryPath(body[CategoryPrefix.Length..].Trim());
                continue;
            }

            items.Add(GiftReader.Read(body, GiftMeta.From(comments), category));
        }

        return items;
    }

    public ExportResult Export(IReadOnlyList<PortableQuestion> questions)
    {
        ArgumentNullException.ThrowIfNull(questions);
        var builder = new StringBuilder();
        string? category = null;
        var skipped = 0;
        foreach (var question in questions)
        {
            var text = GiftWriter.Write(question);
            if (text is null)
            {
                skipped++;
                continue;
            }

            var path = question.CategoryPath ?? string.Empty;
            if (!string.Equals(path, category, StringComparison.Ordinal))
            {
                builder.Append(CategoryPrefix).Append(" $course$/top").Append(path.Length == 0 ? string.Empty : "/" + path).Append("\n\n");
                category = path;
            }

            builder.Append(text).Append("\n\n");
        }

        return new ExportResult(new UTF8Encoding(false).GetBytes(builder.ToString()), skipped);
    }
}
