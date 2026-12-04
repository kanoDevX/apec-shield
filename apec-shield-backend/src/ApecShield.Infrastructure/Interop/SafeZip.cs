using System.IO.Compression;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// Reads a zip into memory with zip-bomb limits (entry count, entry and total size counted while inflating,
/// compression ratio). Nothing is written to disk, so entry names are only normalised, never used as paths.
/// </summary>
internal static class SafeZip
{
    private static readonly byte[] Signature = [0x50, 0x4B, 0x03, 0x04];

    public static bool IsZip(ReadOnlySpan<byte> bytes) => bytes.StartsWith(Signature);

    /// <summary>Entries by normalised name (forward slashes, no leading slash, case-insensitive). Directories are skipped.</summary>
    public static Dictionary<string, byte[]> Read(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var archive = new ZipArchive(new MemoryStream(bytes.ToArray(), writable: false), ZipArchiveMode.Read);
            if (archive.Entries.Count > InteropLimits.MaxZipEntries)
            {
                throw Unsafe();
            }

            var entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var entry in archive.Entries.Where(e => !e.FullName.EndsWith('/')))
            {
                if (entry.Length > InteropLimits.MaxZipEntryBytes
                    || (entry.CompressedLength > 0 && (double)entry.Length / entry.CompressedLength > InteropLimits.MaxCompressionRatio))
                {
                    throw Unsafe();
                }

                var content = ReadBounded(entry);
                total += content.Length;
                if (total > InteropLimits.MaxZipTotalBytes)
                {
                    throw Unsafe();
                }

                entries[Normalize(entry.FullName)] = content;
            }

            return entries;
        }
        catch (InvalidDataException ex)
        {
            throw new InteropFormatException(InteropCodes.FileInvalid, "The archive is damaged.", ex);
        }
    }

    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var parts = new List<string>();
        foreach (var part in name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(part, "..", StringComparison.Ordinal))
            {
                if (parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                }
            }
            else if (!string.Equals(part, ".", StringComparison.Ordinal))
            {
                parts.Add(part);
            }
        }

        return string.Join('/', parts);
    }

    /// <summary>Counts inflated bytes instead of trusting the header.</summary>
    private static byte[] ReadBounded(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > InteropLimits.MaxZipEntryBytes)
            {
                throw Unsafe();
            }
        }

        return buffer.ToArray();
    }

    private static InteropFormatException Unsafe() =>
        new(InteropCodes.ArchiveUnsafe, "The archive is too large or too highly compressed.");
}
