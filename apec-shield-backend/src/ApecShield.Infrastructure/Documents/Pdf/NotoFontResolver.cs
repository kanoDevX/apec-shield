using System.Collections.Concurrent;
using PdfSharp.Fonts;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>
/// Resolves every font request to the embedded Noto Sans (SIL OFL 1.1), which covers Latin, Cyrillic and the Kazakh
/// letters (Ә Ғ Қ Ң Ө Ұ Ү Һ І). The PDF embeds the subset it uses, so documents look the same on every computer.
/// </summary>
internal sealed class NotoFontResolver : IFontResolver
{
    public const string Family = "Noto Sans";
    public const string RegularFace = "NotoSans-Regular";
    public const string BoldFace = "NotoSans-Bold";

    private static readonly ConcurrentDictionary<string, byte[]> Faces = new(StringComparer.Ordinal);

    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) =>
        new(bold ? BoldFace : RegularFace, false, italic);

    public byte[] GetFont(string faceName) => Faces.GetOrAdd(string.Equals(faceName, BoldFace, StringComparison.Ordinal) ? BoldFace : RegularFace, Load);

    /// <summary>The raw TTF of a face (also used by tests to check glyph coverage).</summary>
    public static byte[] Load(string faceName)
    {
        using var stream = typeof(NotoFontResolver).Assembly.GetManifestResourceStream($"Fonts.{faceName}.ttf")
            ?? throw new InvalidOperationException($"Embedded font {faceName} is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
