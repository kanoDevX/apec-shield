using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.Questions;

/// <summary>
/// Create or replace a question. Texts accept a limited HTML subset and are sanitized on save.
/// <see cref="AnswerKey"/> is polymorphic JSON with a <c>type</c> discriminator.
/// </summary>
public sealed record SaveQuestionRequest(
    QuestionType Type,
    string Text,
    decimal Points = 1,
    Difficulty Difficulty = Difficulty.Medium,
    IReadOnlyList<OptionInput>? Options = null,
    AnswerKey? AnswerKey = null,
    string? Explanation = null,
    Guid? ImageFileId = null,
    string? ImageAltText = null,
    decimal? AiConfidence = null,
    string? RowVersion = null);
