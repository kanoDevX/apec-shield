namespace ApecShield.Infrastructure.Documents.Pdf;

internal sealed record ExamRecordData(
    string Module,
    string ModuleCode,
    string Semester,
    string Test,
    IReadOnlyList<string> Teachers,
    DateTimeOffset? ExamDate,
    IReadOnlyList<ExamRecordRow> Rows);
