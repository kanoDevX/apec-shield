using ApecShield.Domain.Academic;

namespace ApecShield.Application.Features.Academic;

public sealed record SaveSemesterRequest(Guid AcademicYearId, SemesterTerm Term, string Name, DateOnly StartsOn, DateOnly EndsOn);
