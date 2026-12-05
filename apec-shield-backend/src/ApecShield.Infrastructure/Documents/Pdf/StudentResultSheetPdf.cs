using ApecShield.Infrastructure.Gradebook;
using MigraDoc.DocumentObjectModel;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>One student's results: one test or the whole module with the final grade.</summary>
internal static class StudentResultSheetPdf
{
    public static byte[] Render(StudentSheetData data, DocumentStamp stamp, DocumentText text)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(stamp);
        ArgumentNullException.ThrowIfNull(text);
        var grades = GradeLabels.For(text.Language);
        var (document, section) = PdfLayout.Begin(stamp, text, text[DocumentText.StudentSheetTitle], Orientation.Portrait);
        PdfLayout.Fields(section,
        [
            (text[DocumentText.Student], data.Student),
            (text[DocumentText.UserName], data.UserName),
            (text[DocumentText.Group], data.Group),
            (text[DocumentText.Semester], data.Semester),
            (text[DocumentText.Module], $"{data.ModuleCode} — {data.Module}"),
            (text[DocumentText.Scope], Scope(data, text)),
        ]);

        var table = PdfLayout.Grid(section,
        [
            (text[DocumentText.Test], 4.6), (text[DocumentText.Date], 2.0), (text[DocumentText.Weight], 1.5), (text[DocumentText.Score], 1.9),
            (text[DocumentText.Percent], 1.3), (text[DocumentText.Letter], 1.2), (text[DocumentText.Traditional], 2.8),
            (text[DocumentText.Status], 2.1),
        ]);
        foreach (var row in data.Rows)
        {
            var g = row.Grade;
            PdfLayout.Row(table, row.Test, stamp.Local(row.Date, "dd.MM.yyyy"), PdfLayout.Number(row.Weight),
                g.Score is null ? null : $"{PdfLayout.Number(g.Score)} / {PdfLayout.Number(g.MaxScore)}", PdfLayout.Number(g.Percent),
                g.Letter, g.Traditional is { } t ? grades.TraditionalName(t) : null, ExamRecordSheetPdf.StatusText(text, g.Status));
        }

        if (data.Final is { } final)
        {
            PdfLayout.Heading(section, text[DocumentText.FinalGrade]);
            PdfLayout.Fields(section,
            [
                (text[DocumentText.Percent], PdfLayout.Number(final.Percent)),
                (text[DocumentText.Letter], final.Letter),
                (text[DocumentText.Gpa], PdfLayout.Number(final.Gpa, "0.00")),
                (text[DocumentText.Traditional], grades.TraditionalName(final.Traditional)),
            ]);
        }

        PdfLayout.Signatures(section, [text[DocumentText.SignTeacher]]);
        return PdfLayout.Render(document);
    }

    private static string? Scope(StudentSheetData data, DocumentText text)
    {
        if (data.WholeModule)
        {
            return text[DocumentText.WholeModule];
        }

        return data.Rows.Count > 0 ? data.Rows[0].Test : null;
    }
}
