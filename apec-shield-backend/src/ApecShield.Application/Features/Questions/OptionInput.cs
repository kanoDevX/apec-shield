namespace ApecShield.Application.Features.Questions;

/// <summary>An answer option. For Ordering, the list order is the correct order and <see cref="IsCorrect"/> is ignored.</summary>
public sealed record OptionInput(string Text, bool IsCorrect = false);
