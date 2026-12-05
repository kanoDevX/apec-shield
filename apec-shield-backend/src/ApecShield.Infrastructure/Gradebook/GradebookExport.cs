using ApecShield.Application.Features.Export;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Modules;
using ClosedXML.Excel;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>The gradebook as XLSX (F11): localised headers, every text cell neutralised against formula injection.</summary>
internal static class GradebookExport
{
    private const string XlsxType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static FileDownload Build(Module module, GradebookDto gradebook, string language, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(gradebook);
        var labels = GradeLabels.For(language);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(labels.GradebookSheet);
        var headers = new List<string> { labels.Student, labels.UserName, labels.Group };
        headers.AddRange(gradebook.Items.Select(i => $"{i.Title} ({i.Weight:0.##}%)"));
        headers.AddRange([labels.WeightedTotal, labels.Adjusted, labels.Final, labels.Letter, labels.Gpa, labels.Traditional, labels.Comment]);
        for (var c = 0; c < headers.Count; c++)
        {
            Text(sheet.Cell(1, c + 1), headers[c]);
            sheet.Cell(1, c + 1).Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var student in gradebook.Students)
        {
            var col = 1;
            Text(sheet.Cell(row, col++), student.FullName);
            Text(sheet.Cell(row, col++), student.UserName);
            Text(sheet.Cell(row, col++), student.GroupName);
            foreach (var cell in student.Cells)
            {
                Number(sheet.Cell(row, col++), cell.Percent);
            }

            Number(sheet.Cell(row, col++), student.WeightedPercent);
            Number(sheet.Cell(row, col++), student.AdjustedPercent);
            Number(sheet.Cell(row, col++), student.Final.Percent);
            Text(sheet.Cell(row, col++), student.Final.Letter);
            Number(sheet.Cell(row, col++), student.Final.Gpa);
            Text(sheet.Cell(row, col++), labels.TraditionalName(student.Final.Traditional));
            Text(sheet.Cell(row, col), student.AdjustmentComment);
            row++;
        }

        if (!gradebook.IsFinal)
        {
            Text(sheet.Cell(row + 1, 1), labels.NotFinal);
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, Math.Min(row, 200), 8, 60);
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return new FileDownload(stream, XlsxType, SpreadsheetText.FileName($"{module.Code}_{labels.GradebookSheet}", date, "xlsx"));
    }

    private static void Text(IXLCell cell, string? value) => cell.SetValue(SpreadsheetText.Neutralise(value));

    private static void Number(IXLCell cell, decimal? value)
    {
        if (value is { } number)
        {
            cell.SetValue(number);
        }
    }
}
