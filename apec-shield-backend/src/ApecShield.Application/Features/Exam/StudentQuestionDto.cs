using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// A question inside a running attempt. Contains nothing that reveals the correct answer:
/// a unit test fails the build if any student DTO gains a key or correctness member.
/// Option and matching ids are opaque and valid for this attempt only.
/// <para>
/// <c>Options</c>: choice / ordering options, or the left column of a matching question, in the attempt's order.
/// <c>MatchTargets</c>: right column of a matching question, shuffled independently (empty otherwise).
/// <c>MaxWords</c>: word limit of an essay. <c>SavedAnswer</c>: the answer saved so far, with the opaque ids.
/// <c>Unit</c>: unit of a numeric or calculated answer (display only). A calculated question's <c>Text</c> already
/// shows this attempt's values; its formula, ranges and expected value are never part of this DTO.
/// <c>QuestionDeadlineAt</c>: end of the question's own time limit (F06), <c>null</c> when it has none.
/// </para>
/// </summary>
public sealed record StudentQuestionDto(
    Guid Id,
    int Position,
    int QuestionCount,
    QuestionType Type,
    string Text,
    decimal Points,
    Guid? ImageFileId,
    string? ImageAltText,
    IReadOnlyList<StudentOptionDto> Options,
    IReadOnlyList<StudentOptionDto> MatchTargets,
    int? MaxWords,
    QuestionAnswer? SavedAnswer,
    string? Unit = null,
    DateTimeOffset? QuestionDeadlineAt = null);
