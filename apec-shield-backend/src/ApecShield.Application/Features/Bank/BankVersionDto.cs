using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.Bank;

/// <summary>One immutable version of a bank question, with its answer key (teachers only).</summary>
public sealed record BankVersionDto(
    Guid Id,
    int VersionNo,
    QuestionType Type,
    string Text,
    decimal Points,
    Difficulty Difficulty,
    IReadOnlyList<OptionDraft> Options,
    AnswerKey? AnswerKey,
    string? Explanation,
    Guid? ImageFileId,
    string? ImageAltText,
    QuestionSource Source,
    decimal? AiConfidence,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    int? TimeLimitSeconds = null);
