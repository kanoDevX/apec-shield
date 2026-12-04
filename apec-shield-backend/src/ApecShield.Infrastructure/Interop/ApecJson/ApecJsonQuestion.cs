using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.ApecJson;

/// <summary>One question of an APEC JSON file; mirrors the bank version, plus tags and category path.</summary>
internal sealed record ApecJsonQuestion(
    QuestionType Type,
    string Text,
    decimal Points = 1,
    Difficulty Difficulty = Difficulty.Medium,
    IReadOnlyList<OptionDraft>? Options = null,
    AnswerKey? AnswerKey = null,
    string? Explanation = null,
    IReadOnlyList<string>? Tags = null,
    string? Category = null,
    ApecJsonImage? Image = null,
    string? Title = null,
    int? TimeLimitSeconds = null);
