using ApecShield.Infrastructure.Gradebook;
using MigraDoc.DocumentObjectModel;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>Exam record sheet (экзаменационная ведомость / емтихан ведомосы) of one test.</summary>
internal static class ExamRecordSheetPdf
{
    public static byte[] Render(ExamRecordData data, DocumentStamp stamp, DocumentText text)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(stamp);
        ArgumentNullException.ThrowIfNull(text);
        var grades = GradeLabels.For(text.Language);
        var (document, section) = PdfLayout.Begin(stamp, text, text[DocumentText.ExamRecordTitle], Orientation.Portrait);
        PdfLayout.Fields(section,
        [
            (text[DocumentText.Semester], data.Semester),
            (text[DocumentText.Module], $"{data.ModuleCode} — {data.Module}"),
            (text[DocumentText.Test], data.Test),
            (text[DocumentText.Teachers], string.Join(", ", data.Teachers)),
            (text[DocumentText.ExamDate], stamp.Local(data.ExamDate, "dd.MM.yyyy")),
        ]);

        var table = PdfLayout.Grid(section,
        [
            ("№", 0.8), (text[DocumentText.Student], 4.6), (text[DocumentText.Group], 2.0), (text[DocumentText.Score], 1.8),
            (text[DocumentText.Percent], 1.3), (text[DocumentText.Letter], 1.2), (text[DocumentText.Traditional], 3.0),
            (text[DocumentText.Status], 2.7),
        ]);
        var number = 1;
        foreach (var row in data.Rows)
        {
            var g = row.Grade;
            PdfLayout.Row(table, (number++).ToString(System.Globalization.CultureInfo.InvariantCulture), row.Student, row.Group,
                g.Score is null ? null : $"{PdfLayout.Number(g.Score)} / {PdfLayout.Number(g.MaxScore)}", PdfLayout.Number(g.Percent),
                g.Letter, g.Traditional is { } t ? grades.TraditionalName(t) : null, StatusText(text, g.Status));
        }

        Totals(section, data, text, grades);
        PdfLayout.Signatures(section, [text[DocumentText.SignTeacher], text[DocumentText.SignHead]]);
        return PdfLayout.Render(document);
    }

    public static string StatusText(DocumentText text, RecordStatus status) => status switch
    {
        RecordStatus.Completed => text[DocumentText.StatusCompleted],
        RecordStatus.Terminated => text[DocumentText.StatusTerminated],
        RecordStatus.Pending => text[DocumentText.StatusPending],
        RecordStatus.InProgress => text[DocumentText.StatusInProgress],
        _ => text[DocumentText.StatusAbsent],
    };

    private static void Totals(Section section, ExamRecordData data, DocumentText text, GradeLabels grades)
    {
        PdfLayout.Heading(section, text[DocumentText.Totals]);
        var present = data.Rows.Where(r => r.Grade.Status != RecordStatus.Absent).ToList();
        var percents = present.Where(r => r.Grade.Percent is not null).Select(r => r.Grade.Percent!.Value).ToList();
        var fields = new List<(string, string?)>
        {
            (text[DocumentText.StudentsTotal], data.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            (text[DocumentText.Present], present.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            (text[DocumentText.Absent], (data.Rows.Count - present.Count).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            (text[DocumentText.Average], percents.Count == 0 ? null : PdfLayout.Number(decimal.Round(percents.Average(), 2))),
        };
        fields.AddRange(present.Where(r => r.Grade.Traditional is not null).GroupBy(r => r.Grade.Traditional!.Value)
            .OrderByDescending(g => g.Key)
            .Select(g => (grades.TraditionalName(g.Key), (string?)g.Count().ToString(System.Globalization.CultureInfo.InvariantCulture))));
        PdfLayout.Fields(section, fields);
    }
}
