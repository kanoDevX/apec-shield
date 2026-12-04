using System.IO.Compression;
using System.Text;
using System.Xml;
using ApecShield.Application.Common.Results;
using ApecShield.Infrastructure.Files;

namespace ApecShield.Infrastructure.Ai.Import;

/// <summary>
/// Decides what an AI import upload really is (spec BE07 §1.2). The extension must be allowed <b>and</b> agree with the
/// content: PDF magic, PNG/JPEG signatures, strict UTF-8/UTF-16 text without NUL characters, or an Office Open XML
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

    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];

    public static IReadOnlyList<string> AllowedExtensions { get; } =
        [".pdf", ".docx", ".txt", ".xlsx", ".csv", ".png", ".jpg", ".jpeg"];

    public static Result<InspectedAiFile> Inspect(ReadOnlySpan<byte> content, string? fileName)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension, StringComparer.Ordinal))
        {
            return Error.Validation(TypeNotAllowed, detail: "Allowed: PDF, DOCX, TXT, XLSX, CSV, PNG, JPG.");
        }

        return extension switch
        {
            ".pdf" => content.StartsWith(Pdf) ? new InspectedAiFile("application/pdf", extension) : Mismatch(),
            ".docx" => Package(content.ToArray(), DocxMain, extension,
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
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

        string text;
        try
        {
            text = encoding.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return Error.Validation(EncodingInvalid, detail: "Save the file as UTF-8 or UTF-16 text.");
        }

        if (text.Contains('\0', StringComparison.Ordinal))
        {
            return Mismatch();
        }

        return new InspectedAiFile(string.Equals(extension, ".csv", StringComparison.Ordinal) ? "text/csv" : "text/plain",
            extension);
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
