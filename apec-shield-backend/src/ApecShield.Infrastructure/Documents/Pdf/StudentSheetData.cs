using ApecShield.Application.Features.Gradebook;

namespace ApecShield.Infrastructure.Documents.Pdf;

internal sealed record StudentSheetData(
    string Student,
    string UserName,
    string? Group,
    string Module,
    string ModuleCode,
    string Semester,
    bool WholeModule,
    IReadOnlyList<StudentSheetRow> Rows,
    GradeSummaryDto? Final);
