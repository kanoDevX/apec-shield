namespace ApecShield.Domain.Questions;

/// <summary>Input used to (re)create the options of a question.</summary>
public sealed record OptionDraft(string Text, bool IsCorrect);
