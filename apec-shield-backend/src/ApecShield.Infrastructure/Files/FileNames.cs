using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Files;

/// <summary>Client file names are kept for display only: no path, no control or reserved characters, bounded length.</summary>
internal static class FileNames
{
    public static string Display(string? fileName, string fallback)
    {
        var name = Path.GetFileName(fileName ?? string.Empty);
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Where(c => !char.IsControl(c) && Array.IndexOf(invalid, c) < 0).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            cleaned = fallback;
        }

        return cleaned.Length <= DomainLimits.FileName ? cleaned : cleaned[..DomainLimits.FileName];
    }

    /// <summary>Reads at most <paramref name="maxBytes"/>; <c>null</c> when the stream is longer.</summary>
    public static async Task<byte[]?> ReadBoundedAsync(Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}
