using System.IO.Compression;
using System.Text;

namespace ApecShield.IntegrationTests.Ai;

/// <summary>Small Office Open XML packages for upload tests.</summary>
public static class TestDocuments
{
    private const string DocxMain = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    private const string XlsxMain = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";

    public static byte[] Docx() =>
        Package(DocxMain, "word/document.xml", "<w:document><w:body><w:p><w:r><w:t>1. Что такое пористость?</w:t></w:r></w:p></w:body></w:document>");

    /// <summary>20 MB of zeros in a few kilobytes: the compression ratio gives it away.</summary>
    public static byte[] ZipBombDocx() =>
        Package(DocxMain, "word/document.xml", "<w:document/>", ("word/media/filler.bin", new byte[20 * 1024 * 1024]));

    public static byte[] XlsxWithMacros() =>
        Package(XlsxMain, "xl/workbook.xml", "<workbook/>", ("xl/vbaProject.bin", [0xD0, 0xCF, 0x11, 0xE0]));

    private static byte[] Package(string mainType, string mainPart, string mainXml, (string Name, byte[] Content)? extra = null)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "[Content_Types].xml", Encoding.UTF8.GetBytes(
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                + $"<Override PartName=\"/{mainPart}\" ContentType=\"{mainType}\"/></Types>"));
            Write(archive, mainPart, Encoding.UTF8.GetBytes(mainXml));
            if (extra is { } part)
            {
                Write(archive, part.Name, part.Content);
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
