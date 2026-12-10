using System.IO.Compression;
using System.Text;

namespace ApecShield.UnitTests.Ai;

/// <summary>Minimal Office Open XML packages built in memory for upload tests.</summary>
public static class OfficePackages
{
    public const string DocxMain = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    public const string XlsxMain = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";
    public const string XlsmMain = "application/vnd.ms-excel.sheet.macroEnabled.main+xml";
    public const string PptxMain = "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";
    public const string PptmMain = "application/vnd.ms-powerpoint.presentation.macroEnabled.main+xml";

    public static byte[] Docx(string text = "1. What is porosity? a) Pore volume b) Rock mass") =>
        Package(DocxMain, "word/document.xml", $"<w:document><w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body></w:document>");

    public static byte[] Xlsx() => Package(XlsxMain, "xl/workbook.xml", "<workbook/>");

    public static byte[] Pptx() => Package(PptxMain, "ppt/presentation.xml", "<p:presentation/>");

    public static byte[] Pptm() => Package(PptmMain, "ppt/presentation.xml", "<p:presentation/>");

    /// <summary>A workbook that declares a normal main part but carries a VBA project.</summary>
    public static byte[] XlsxWithMacros() =>
        Package(XlsxMain, "xl/workbook.xml", "<workbook/>", extra: ("xl/vbaProject.bin", new byte[] { 0xD0, 0xCF, 0x11, 0xE0 }));

    public static byte[] Xlsm() => Package(XlsmMain, "xl/workbook.xml", "<workbook/>");

    /// <summary>A document whose part inflates far beyond the allowed compression ratio (a zip bomb).</summary>
    public static byte[] ZipBombDocx(int inflatedMegabytes = 20) =>
        Package(DocxMain, "word/document.xml", "<w:document/>",
            extra: ("word/media/filler.bin", new byte[inflatedMegabytes * 1024 * 1024]));

    public static byte[] ManyEntriesDocx(int entries) =>
        Package(DocxMain, "word/document.xml", "<w:document/>",
            extras: Enumerable.Range(0, entries).Select(i => ($"word/parts/p{i}.xml", "<p/>"u8.ToArray())).ToArray());

    private static byte[] Package(string mainContentType, string mainPart, string mainXml, (string Name, byte[] Content)? extra = null,
        (string Name, byte[] Content)[]? extras = null)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "[Content_Types].xml", Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
                + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                + $"<Override PartName=\"/{mainPart}\" ContentType=\"{mainContentType}\"/></Types>"));
            Write(archive, mainPart, Encoding.UTF8.GetBytes(mainXml));
            if (extra is { } single)
            {
                Write(archive, single.Name, single.Content);
            }

            foreach (var (name, content) in extras ?? [])
            {
                Write(archive, name, content);
            }
        }

        return buffer.ToArray();
    }

    private static void Write(ZipArchive archive, string name, byte[] content)
    {
        using var stream = archive.CreateEntry(name, CompressionLevel.SmallestSize).Open();
        stream.Write(content);
    }
}
