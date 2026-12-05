using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>Shared layout of the official documents: A4, Noto Sans, college header, QR footer, tables and signature lines.</summary>
internal static class PdfLayout
{
    private static readonly Color Rule = new(0x9E, 0x9E, 0x9E);
    private static readonly Color HeaderFill = new(0xEC, 0xEF, 0xF1);

    public static (Document Document, Section Section) Begin(DocumentStamp stamp, DocumentText text, string title, Orientation orientation)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        ArgumentNullException.ThrowIfNull(text);
        var document = new Document();
        document.Info.Title = title;
        document.Info.Author = stamp.College;
        document.Info.Subject = stamp.Number;
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = NotoFontResolver.Family;
        normal.Font.Size = 9.5;
        var heading = document.Styles[StyleNames.Heading1]!;
        heading.Font.Size = 13;
        heading.Font.Bold = true;
        heading.ParagraphFormat.SpaceBefore = Unit.FromPoint(6);
        heading.ParagraphFormat.SpaceAfter = Unit.FromPoint(6);
        heading.ParagraphFormat.Alignment = ParagraphAlignment.Center;

        var section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = orientation;
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(3.2);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.8);
        Header(section, stamp);
        Footer(section, stamp, text);
        section.AddParagraph(title, StyleNames.Heading1);
        return (document, section);
    }

    public static void Fields(Section section, IEnumerable<(string Label, string? Value)> fields)
    {
        ArgumentNullException.ThrowIfNull(section);
        var table = section.AddTable();
        table.AddColumn(Unit.FromCentimeter(5));
        table.AddColumn(Unit.FromCentimeter(12));
        foreach (var (label, value) in fields)
        {
            var row = table.AddRow();
            row.Cells[0].AddParagraph(label).Format.Font.Bold = true;
            row.Cells[1].AddParagraph(string.IsNullOrWhiteSpace(value) ? "—" : value);
        }

        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);
    }

    public static Table Grid(Section section, IReadOnlyList<(string Header, double WidthCm)> columns)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(columns);
        var table = section.AddTable();
        table.Borders.Width = 0.5;
        table.Borders.Color = Rule;
        table.Format.Font.Size = 8.5;
        foreach (var (_, width) in columns)
        {
            table.AddColumn(Unit.FromCentimeter(width));
        }

        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Shading.Color = HeaderFill;
        header.Format.Font.Bold = true;
        for (var i = 0; i < columns.Count; i++)
        {
            header.Cells[i].AddParagraph(columns[i].Header);
        }

        return table;
    }

    public static void Row(Table table, params string?[] cells)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(cells);
        var row = table.AddRow();
        for (var i = 0; i < cells.Length; i++)
        {
            row.Cells[i].AddParagraph(cells[i] ?? "—");
        }
    }

    public static void Heading(Section section, string text)
    {
        ArgumentNullException.ThrowIfNull(section);
        var paragraph = section.AddParagraph(text);
        paragraph.Format.Font.Bold = true;
        paragraph.Format.Font.Size = 10.5;
        paragraph.Format.SpaceBefore = Unit.FromPoint(10);
        paragraph.Format.SpaceAfter = Unit.FromPoint(4);
    }

    public static void Signatures(Section section, IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(section);
        section.AddParagraph().Format.SpaceBefore = Unit.FromPoint(14);
        var table = section.AddTable();
        table.AddColumn(Unit.FromCentimeter(7));
        table.AddColumn(Unit.FromCentimeter(5));
        table.AddColumn(Unit.FromCentimeter(5));
        foreach (var role in roles)
        {
            var row = table.AddRow();
            row.TopPadding = Unit.FromPoint(12);
            row.Cells[0].AddParagraph(role);
            row.Cells[1].AddParagraph("____________________");
            row.Cells[2].AddParagraph("«___» __________ 20__");
        }
    }

    public static void BlankLines(Section section, int count)
    {
        ArgumentNullException.ThrowIfNull(section);
        for (var i = 0; i < count; i++)
        {
            section.AddParagraph(new string('_', 95)).Format.SpaceBefore = Unit.FromPoint(8);
        }
    }

    public static byte[] Render(Document document)
    {
        PdfFonts.EnsureRegistered();
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    public static string Number(decimal? value, string format = "0.##") =>
        value is { } v ? v.ToString(format, CultureInfo.InvariantCulture) : "—";

    private static void Header(Section section, DocumentStamp stamp)
    {
        var header = section.Headers.Primary.AddParagraph(stamp.College);
        header.Format.Alignment = ParagraphAlignment.Center;
        header.Format.Font.Bold = true;
        header.Format.Font.Size = 11;
        header.Format.Borders.Bottom.Width = 0.5;
        header.Format.Borders.Bottom.Color = Rule;
    }

    private static void Footer(Section section, DocumentStamp stamp, DocumentText text)
    {
        var table = section.Footers.Primary.AddTable();
        table.AddColumn(Unit.FromCentimeter(2.4));
        table.AddColumn(Unit.FromCentimeter(14.5));
        var row = table.AddRow();
        var image = row.Cells[0].AddImage("base64:" + Convert.ToBase64String(QrCode.Png(stamp.VerifyUrl)));
        image.Width = Unit.FromCentimeter(2.2);
        image.LockAspectRatio = true;
        var info = row.Cells[1];
        info.Format.Font.Size = 7.5;
        info.AddParagraph($"{text[DocumentText.DocumentNumber]}: {stamp.Number}");
        info.AddParagraph($"{text[DocumentText.IssuedAt]}: {stamp.Local(stamp.IssuedAt)} · {text[DocumentText.IssuedBy]}: {stamp.IssuedBy}");
        info.AddParagraph($"{text[DocumentText.VerifyAt]}: {stamp.VerifyUrl}");
        var page = info.AddParagraph($"{text[DocumentText.Page]} ");
        page.AddPageField();
        page.AddText(" / ");
        page.AddNumPagesField();
    }
}
