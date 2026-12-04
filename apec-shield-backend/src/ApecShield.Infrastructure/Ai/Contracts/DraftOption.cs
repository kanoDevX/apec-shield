namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>An answer option of a detected choice question.</summary>
internal sealed record DraftOption(string Text, bool IsCorrect);
