namespace ApecShield.Application.Features.Academic;

public sealed record AcademicYearDto(Guid Id, string Name, DateOnly StartsOn, DateOnly EndsOn, IReadOnlyList<SemesterDto> Semesters);
