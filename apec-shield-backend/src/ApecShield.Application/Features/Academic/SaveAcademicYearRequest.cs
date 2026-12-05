namespace ApecShield.Application.Features.Academic;

public sealed record SaveAcademicYearRequest(string Name, DateOnly StartsOn, DateOnly EndsOn);
