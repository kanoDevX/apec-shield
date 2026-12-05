using MigraDoc.DocumentObjectModel;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>Violation incident report of one attempt, for the disciplinary commission.</summary>
internal static class IncidentReportPdf
{
    public static byte[] Render(IncidentData data, DocumentStamp stamp, DocumentText text)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(stamp);
        ArgumentNullException.ThrowIfNull(text);
        var (document, section) = PdfLayout.Begin(stamp, text, text[DocumentText.IncidentTitle], Orientation.Portrait);
        PdfLayout.Fields(section,
        [
            (text[DocumentText.Student], $"{data.Student} ({data.UserName})"),
            (text[DocumentText.Group], data.Group),
            (text[DocumentText.Module], data.Module),
            (text[DocumentText.Test], data.Test),
            (text[DocumentText.Attempt], data.AttemptNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            (text[DocumentText.Started], stamp.Local(data.StartedAt)),
            (text[DocumentText.Ended], stamp.Local(data.EndedAt)),
            (text[DocumentText.Status], ExamRecordSheetPdf.StatusText(text, data.Status)),
            (text[DocumentText.EndReason], data.EndReason),
            (text[DocumentText.Violations], data.ViolationCount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        ]);

        PdfLayout.Heading(section, text[DocumentText.Timeline]);
        var table = PdfLayout.Grid(section, [(text[DocumentText.Time], 3.2), (text[DocumentText.Event], 6.0), (text[DocumentText.Detail], 8.2)]);
        foreach (var entry in data.Timeline)
        {
            PdfLayout.Row(table, stamp.Local(entry.At, "dd.MM.yyyy HH:mm:ss"), entry.Event, entry.Detail);
        }

        Ai(section, data.Ai, text, stamp);
        PdfLayout.Heading(section, text[DocumentText.VerdictTitle]);
        PdfLayout.Fields(section,
        [
            (text[DocumentText.Verdict], text.Of("Verdict", data.Verdict)),
            (text[DocumentText.Note], data.VerdictNote),
        ]);

        PdfLayout.Heading(section, text[DocumentText.ExplanationTitle]);
        PdfLayout.BlankLines(section, 6);
        PdfLayout.Signatures(section, [text[DocumentText.SignStudent], text[DocumentText.SignTeacher], text[DocumentText.SignCommission]]);
        return PdfLayout.Render(document);
    }

    private static void Ai(Section section, AiIntegritySummary? ai, DocumentText text, DocumentStamp stamp)
    {
        PdfLayout.Heading(section, text[DocumentText.AiTitle]);
        var note = section.AddParagraph(text[DocumentText.AiAdvisory]);
        note.Format.Font.Italic = true;
        note.Format.SpaceAfter = Unit.FromPoint(4);
        if (ai is null)
        {
            section.AddParagraph(text[DocumentText.NoAi]);
            return;
        }

        PdfLayout.Fields(section,
        [
            (text[DocumentText.RiskLevel], $"{text.Of("Risk", ai.Level)} ({ai.Score}/100) · {stamp.Local(ai.GeneratedAt)}"),
            (text[DocumentText.Signals], ai.Signals.Count == 0 ? null : string.Join(", ", ai.Signals)),
        ]);
        section.AddParagraph(ai.Summary);
    }
}
