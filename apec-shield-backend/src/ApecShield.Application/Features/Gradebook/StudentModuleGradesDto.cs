namespace ApecShield.Application.Features.Gradebook;

/// <summary><see cref="Final"/> is shown only when every item of the module is published and the weights sum to 100.</summary>
public sealed record StudentModuleGradesDto(
    Guid ModuleId,
    string SubjectName,
    string Code,
    string SemesterName,
    IReadOnlyList<StudentGradeItemDto> Items,
    GradeSummaryDto? Final);
