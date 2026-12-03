namespace ApecShield.Infrastructure.Files;

/// <summary>Magic-byte detection; the extension must agree with the content.</summary>
internal static class FileSignatures
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Riff = "RIFF"u8.ToArray();
    private static readonly byte[] Webp = "WEBP"u8.ToArray();

    public static ImageFormat? DetectImage(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(Png))
        {
            return ImageFormat.Png;
        }

        if (header.StartsWith(Jpeg))
        {
            return ImageFormat.Jpeg;
        }

        return header.Length >= 12 && header.StartsWith(Riff) && header[8..12].SequenceEqual(Webp) ? ImageFormat.Webp : null;
    }

    public static bool ExtensionMatches(ImageFormat format, string extension) => format switch
    {
        ImageFormat.Png => string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase),
        ImageFormat.Jpeg => string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase),
        ImageFormat.Webp => string.Equals(extension, ".webp", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    public static string ContentType(ImageFormat format) => format switch
    {
        ImageFormat.Png => "image/png",
        ImageFormat.Jpeg => "image/jpeg",
        _ => "image/webp",
    };

    public static string Extension(ImageFormat format) => format switch
    {
        ImageFormat.Png => "png",
        ImageFormat.Jpeg => "jpg",
        _ => "webp",
    };
}
