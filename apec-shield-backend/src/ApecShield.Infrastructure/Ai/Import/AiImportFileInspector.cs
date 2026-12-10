using System.IO.Compression;
using System.Text;
using System.Xml;
using ApecShield.Application.Common.Results;
using ApecShield.Infrastructure.Files;

namespace ApecShield.Infrastructure.Ai.Import;

/// <summary>
/// Decides what an AI import upload really is. The extension must be allowed <b>and</b> agree with the
/// content: PDF magic, PNG/JPEG signatures, strict UTF-8/UTF-16 text without NUL characters (or, failing UTF-8,
/// Windows-1251 text without control characters, as the AI service also decodes it), or an Office Open XML
/// package whose <c>[Content_Types].xml</c> declares the expected main part. Packages are rejected before any parsing if
/// they look like zip bombs (entry count, entry/total uncompressed size, compression ratio) or carry macros.
/// </summary>
internal static class AiImportFileInspector
{
    public const string TypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
    public const string ContentMismatch = "FILE_CONTENT_MISMATCH";
    public const string ArchiveUnsafe = "FILE_ARCHIVE_UNSAFE";
    public const string MacrosNotAllowed = "FILE_MACROS_NOT_ALLOWED";
    public const string EncodingInvalid = "FILE_ENCODING_INVALID";

    public const int MaxZipEntries = 1000;
    public const long MaxEntryBytes = 50L * 1024 * 1024;
    public const long MaxTotalBytes = 100L * 1024 * 1024;
    public const double MaxCompressionRatio = 100;

    private const long MaxContentTypesBytes = 1024 * 1024;
    private const string DocxMain = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    private const string XlsxMain = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";
    private const string PptxMain = "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";

    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];

    // Part of the shared framework (no package); used directly, so the process-wide encoding registry is left alone.
    private static readonly Lazy<Encoding> Cp1251 = new(() =>
        CodePagesEncodingProvider.Instance.GetEncoding(1251, EncoderFallback.ExceptionFallback,
            DecoderFallback.ExceptionFallback)!);

    public static IReadOnlyList<string> AllowedExtensions { get; } =
        [".pdf", ".docx", ".pptx", ".txt", ".xlsx", ".csv", ".png", ".jpg", ".jpeg"];

    public static Result<InspectedAiFile> Inspect(ReadOnlySpan<byte> content, string? fileName)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension, StringComparer.Ordinal))
        {
            return Error.Validation(TypeNotAllowed, detail: "Allowed: PDF, DOCX, PPTX, TXT, XLSX, CSV, PNG, JPG.");
        }

        return extension switch
        {
            ".pdf" => content.StartsWith(Pdf) ? new InspectedAiFile("application/pdf", extension) : Mismatch(),
            ".docx" => Package(content.ToArray(), DocxMain, extension,
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ".pptx" => Package(content.ToArray(), PptxMain, extension,
                "application/vnd.openxmlformats-officedocument.presentationml.presentation"),
            ".xlsx" => Package(content.ToArray(), XlsxMain, extension,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            ".txt" or ".csv" => Text(content, extension),
            _ => Image(content, extension),
        };
    }

    private static Result<InspectedAiFile> Image(ReadOnlySpan<byte> content, string extension) =>
        FileSignatures.DetectImage(content[..Math.Min(16, content.Length)]) is { } format
        && format != ImageFormat.Webp && FileSignatures.ExtensionMatches(format, extension)
            ? new InspectedAiFile(FileSignatures.ContentType(format), extension)
            : Mismatch();

    private static Result<InspectedAiFile> Text(ReadOnlySpan<byte> content, string extension)
    {
        if (content.StartsWith(Zip) || content.StartsWith(Pdf))
        {
            return Mismatch();
        }

        Encoding encoding = content switch
        {
            [0xFF, 0xFE, ..] => new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true),
            [0xFE, 0xFF, ..] => new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true),
            _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
        };

        // Same order as the AI service's decode_text: UTF-16 with BOM, UTF-8, then legacy Windows-1251 (Cyrillic "ANSI").
        var text = TryDecode(encoding, content) ?? (encoding is UTF8Encoding ? LegibleCp1251(content) : null);
        if (text is null)
        {
            return Error.Validation(EncodingInvalid, detail: "Save the file as UTF-8, UTF-16 or Windows-1251 text.");
        }

        if (text.Contains('\0', StringComparison.Ordinal))
        {
            return Mismatch();
        }

        return new InspectedAiFile(string.Equals(extension, ".csv", StringComparison.Ordinal) ? "text/csv" : "text/plain",
            extension);
    }

    private static string? TryDecode(Encoding encoding, ReadOnlySpan<byte> content)
    {
        try
        {
            return encoding.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>
    /// The content as Windows-1251 text, or <c>null</c> unless every byte maps to a character and the only control
    /// characters are tab, line feed, form feed and carriage return. Binary data almost always fails the second rule.
    /// </summary>
    private static string? LegibleCp1251(ReadOnlySpan<byte> content)
    {
        var text = TryDecode(Cp1251.Value, content);
        return text is not null && !text.Any(c => char.IsControl(c) && c is not ('\t' or '\n' or '\f' or '\r'))
            ? text
            : null;
    }

    private static Result<InspectedAiFile> Package(byte[] content, string expectedMain, string extension, string contentType)
    {
        if (!content.AsSpan().StartsWith(Zip))
        {
            return Mismatch();
        }

        try
        {
            using var archive = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
            if (CheckLimits(archive, content.Length) is { } unsafeArchive)
            {
                return unsafeArchive;
            }

            var declared = DeclaredContentTypes(archive);
            if (declared is null)
            {
                return Mismatch();
            }

            if (declared.Any(t => t.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase)
                                  || t.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)))
            {
                return Error.Validation(MacrosNotAllowed, detail: "Files with macros are not accepted.");
            }

            return declared.Contains(expectedMain, StringComparer.OrdinalIgnoreCase)
                ? new InspectedAiFile(contentType, extension)
                : Mismatch();
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or IOException)
        {
            return Mismatch();
        }
    }

    /// <summary>Header-based checks; .NET also refuses to inflate an entry beyond its declared size.</summary>
    private static Error? CheckLimits(ZipArchive archive, long packageBytes)
    {
        if (archive.Entries.Count > MaxZipEntries)
        {
            return Unsafe();
        }

        long total = 0;
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase))
            {
                return Error.Validation(MacrosNotAllowed, detail: "Files with macros are not accepted.");
            }

            var ratio = entry.CompressedLength == 0 ? 0 : entry.Length / (double)entry.CompressedLength;
            if (entry.Length > MaxEntryBytes || (entry.Length > 1024 * 1024 && ratio > MaxCompressionRatio))
            {
                return Unsafe();
            }

            total += entry.Length;
        }

        return total > MaxTotalBytes || total / (double)Math.Max(1, packageBytes) > MaxCompressionRatio ? Unsafe() : null;
    }

    /// <summary>Content types of <c>[Content_Types].xml</c> (Default and Override), or <c>null</c> if it is missing.</summary>
    private static List<string>? DeclaredContentTypes(ZipArchive archive)
    {
        var entry = archive.GetEntry("[Content_Types].xml");
        if (entry is null || entry.Length > MaxContentTypesBytes)
        {
            return null;
        }

        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxContentTypesBytes,
        });
        var types = new List<string>();
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.GetAttribute("ContentType") is { } type)
            {
                types.Add(type);
            }
        }

        return types;
    }

    private static Error Mismatch() =>
        Error.Validation(ContentMismatch, detail: "The file content does not match its extension.");

    private static Error Unsafe() =>
        Error.Validation(ArchiveUnsafe, detail: "The document is too large or too compressed to be processed safely.");
}
