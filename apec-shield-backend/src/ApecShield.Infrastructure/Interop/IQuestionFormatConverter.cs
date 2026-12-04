using ApecShield.Application.Features.Interop;

namespace ApecShield.Infrastructure.Interop;

/// <summary>One exchange format. Parsing never touches the network or the disk; it throws <see cref="InteropFormatException"/> for unreadable files.</summary>
internal interface IQuestionFormatConverter
{
    QuestionFormat Format { get; }

    bool CanExport { get; }

    string ContentType { get; }

    string FileExtension { get; }

    IReadOnlyList<ParsedItem> Parse(ReadOnlyMemory<byte> file);

    ExportResult Export(IReadOnlyList<PortableQuestion> questions);
}
