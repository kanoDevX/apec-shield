namespace ApecShield.Application.Features.Gradebook;

/// <summary>A total percentage with its letter, GPA and traditional 5-point grade on the module's scale.</summary>
public sealed record GradeSummaryDto(decimal Percent, string Letter, decimal Gpa, int Traditional);
