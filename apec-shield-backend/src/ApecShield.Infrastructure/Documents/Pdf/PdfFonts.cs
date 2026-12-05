using PdfSharp.Fonts;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>Registers <see cref="NotoFontResolver"/> once per process (PDFsharp keeps one global resolver).</summary>
internal static class PdfFonts
{
    private static readonly Lock Gate = new();

    public static void EnsureRegistered()
    {
        lock (Gate)
        {
            if (GlobalFontSettings.FontResolver is not NotoFontResolver)
            {
                GlobalFontSettings.FontResolver = new NotoFontResolver();
            }
        }
    }
}
