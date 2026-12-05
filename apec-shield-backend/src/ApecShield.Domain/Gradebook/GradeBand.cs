namespace ApecShield.Domain.Gradebook;

/// <summary>
/// One band of a grading scale: every percentage from <see cref="MinPercent"/> (inclusive) up to the next band's
/// minimum (exclusive) gets this letter, GPA and traditional 5-point grade.
/// </summary>
public sealed record GradeBand(decimal MinPercent, string Letter, decimal Gpa, int Traditional);
