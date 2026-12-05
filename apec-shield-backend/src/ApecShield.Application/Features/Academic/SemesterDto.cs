using ApecShield.Domain.Academic;

namespace ApecShield.Application.Features.Academic;

public sealed record SemesterDto(
    Guid Id,
    Guid AcademicYearId,
    string AcademicYearName,
    SemesterTerm Term,
    string Name,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    bool IsCurrent,
    int ModuleCount);
