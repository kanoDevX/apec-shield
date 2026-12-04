using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Domain.Questions;

/// <summary>Everything needed to create or replace a question.</summary>
public sealed record QuestionContent(
    QuestionType Type,
    string Text,
    decimal Points,
    Difficulty Difficulty = Difficulty.Medium,
    IReadOnlyList<OptionDraft>? Options = null,
    AnswerKey? AnswerKey = null,
    string? Explanation = null,
    Guid? ImageFileId = null,
    string? ImageAltText = null,
    QuestionSource Source = QuestionSource.Manual,
    decimal? AiConfidence = null,
    int? TimeLimitSeconds = null);
