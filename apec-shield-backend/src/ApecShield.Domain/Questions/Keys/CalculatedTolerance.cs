namespace ApecShield.Domain.Questions.Keys;

/// <summary>Tolerance of a calculated answer: <c>Absolute</c> (± value) or <c>Relative</c> (± value × |expected|, 0–1).</summary>
public sealed record CalculatedTolerance(ToleranceType Type, decimal Value);
