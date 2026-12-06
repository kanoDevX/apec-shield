using System.IO.Compression;
using System.Text;
using ApecShield.Application.Common.Results;
using ClosedXML.Excel;

namespace ApecShield.Infrastructure.Admin.BulkImport;

/// <summary>
/// Reads <c>FullName, Group, PreferredLanguage, IsMinor</c> rows from CSV (UTF-8, comma or semicolon) or XLSX.
/// File type is decided by magic bytes, not by the client's name or content type. XLSX archives are
/// inspected before parsing to stop zip bombs (entry count and total uncompressed size).
/// </summary>
internal static class StudentFileReader
{
    public const int MaxRows = 2000;
    public const long MaxFileBytes = 5 * 1024 * 1024;
    private const long MaxUncompressedBytes = 50 * 1024 * 1024;
    private const int MaxZipEntries = 500;

    public static async Task<Result<IReadOnlyList<StudentRow>>> ReadAsync(Stream file, string fileName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0 || buffer.Length > MaxFileBytes)
        {
            return Error.Validation("IMPORT_FILE_SIZE_INVALID");
        }

        var bytes = buffer.ToArray();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var isZip = bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04;

        if (string.Equals(extension, ".xlsx", StringComparison.Ordinal) && isZip)
        {
            return ReadXlsx(bytes);
        }

        if (string.Equals(extension, ".csv", StringComparison.Ordinal) && !isZip && !bytes.Contains((byte)0))
        {
            return ReadCsv(bytes);
        }

        return Error.Validation("IMPORT_FILE_TYPE_INVALID", detail: "Upload a .csv (UTF-8) or .xlsx file.");
    }

    private static Result<IReadOnlyList<StudentRow>> ReadXlsx(byte[] bytes)
    {
        using (var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
        {
            if (archive.Entries.Count > MaxZipEntries || archive.Entries.Sum(e => e.Length) > MaxUncompressedBytes)
            {
                return Error.Validation("IMPORT_FILE_TOO_COMPLEX");
            }
        }

        try
        {
            using var workbook = new XLWorkbook(new MemoryStream(bytes));
            var sheet = workbook.Worksheets.First();
            var rows = sheet.RangeUsed()?.RowsUsed().Select(r => r.Cells(1, 4).Select(c => c.GetString()).ToArray()).ToList() ?? [];
            return Map(rows);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or ArgumentException or InvalidOperationException)
        {
            return Error.Validation("IMPORT_FILE_UNREADABLE");
        }
    }

    private static Result<IReadOnlyList<StudentRow>> ReadCsv(byte[] bytes)
    {
        string text;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Error.Validation("IMPORT_FILE_ENCODING", detail: "Save the CSV as UTF-8.");
        }

        var firstLine = text.Split('\n', 2)[0];
        var delimiter = firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';
        return Map(ParseCsv(text, delimiter));
    }

    private static Result<IReadOnlyList<StudentRow>> Map(List<string[]> rows)
    {
        if (rows.Count < 2)
        {
            return Error.Validation("IMPORT_FILE_EMPTY");
        }

        if (rows.Count - 1 > MaxRows)
        {
            return Error.Validation("IMPORT_TOO_MANY_ROWS", detail: $"At most {MaxRows} students per file.");
        }

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToArray();
        if (header.Length == 0 || !header[0].Contains("name", StringComparison.Ordinal))
        {
            return Error.Validation("IMPORT_HEADER_INVALID", detail: "Expected columns: FullName, Group, PreferredLanguage, IsMinor.");
        }

        var result = new List<StudentRow>(rows.Count - 1);
        for (var i = 1; i < rows.Count; i++)
        {
            var cells = rows[i];
            string Cell(int index) => index < cells.Length ? cells[index].Trim() : string.Empty;
            if (cells.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            result.Add(new StudentRow(i + 1, Cell(0), NullIfEmpty(Cell(1)), NullIfEmpty(Cell(2))?.ToLowerInvariant(), ParseMinor(Cell(3))));
        }

        return result;
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    /// <summary>The optional IsMinor column (spec §14 #17): empty means an adult; yes/no in en, ru or kk, or 1/0.</summary>
    internal static bool? ParseMinor(string value) => value.Trim().ToLowerInvariant() switch
    {
        "" or "0" or "false" or "no" or "n" or "нет" or "жоқ" => false,
        "1" or "true" or "yes" or "y" or "да" or "иә" => true,
        _ => null,
    };

    /// <summary>Minimal RFC 4180 parser: quoted fields, doubled quotes, CRLF/LF line endings.</summary>
    internal static List<string[]> ParseCsv(string text, char delimiter)
    {
        var rows = new List<string[]>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i++];
            if (quoted)
            {
                if (c == '"' && i < text.Length && text[i] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\n')
            {
                fields.Add(field.ToString().TrimEnd('\r'));
                field.Clear();
                rows.Add([.. fields]);
                fields.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString().TrimEnd('\r'));
            rows.Add([.. fields]);
        }

        return rows;
    }
}
