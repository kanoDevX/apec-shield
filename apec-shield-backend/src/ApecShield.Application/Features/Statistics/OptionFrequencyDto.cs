namespace ApecShield.Application.Features.Statistics;

/// <summary>How often an option was chosen (distractor analysis).</summary>
public sealed record OptionFrequencyDto(string OptionId, string Text, bool IsCorrect, int Count);
