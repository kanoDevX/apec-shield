namespace ApecShield.Application.Features.Gradebook;

public sealed record GradeBandDto(decimal MinPercent, string Letter, decimal Gpa, int Traditional);
