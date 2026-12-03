using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.Questions;

/// <summary>
/// A question with its answer key, for the owning teacher only. Student endpoints use the
/// separate types in <c>Features.Exam</c>, which have no key or correctness members.
/// </summary>
public sealed record TeacherQuestionDto(
    Guid Id,
    QuestionType Type,
    string Text,
    decimal Points,
    Difficulty Difficulty,
    int OrderIndex,
    IReadOnlyList<TeacherOptionDto> Options,
    AnswerKey? AnswerKey,
    string? Explanation,
    Guid? ImageFileId,
    string? ImageAltText,
    QuestionSource Source,
    decimal? AiConfidence,
    string RowVersion);
