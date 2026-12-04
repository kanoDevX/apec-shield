namespace ApecShield.Application.Features.Questions;

/// <summary>One drawn value set: the values, the exact expected answer, the rounded answer as shown, the substituted text.</summary>
public sealed record CalculatedSampleDto(IReadOnlyDictionary<string, decimal> Values, double Expected, string ExpectedText, string? Text);
