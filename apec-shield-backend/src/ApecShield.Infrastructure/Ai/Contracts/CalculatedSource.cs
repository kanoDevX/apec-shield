namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>The numeric question to turn into a calculated one (its text, answer, tolerance and unit).</summary>
internal sealed record CalculatedSource(string QuestionRef, string Text, decimal Value, decimal Tolerance, string? Unit,
    string? Explanation);
