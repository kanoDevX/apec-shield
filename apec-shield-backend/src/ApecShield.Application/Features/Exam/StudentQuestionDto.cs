using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// A question inside a running attempt. Contains nothing that reveals the correct answer:
/// a unit test fails the build if any student DTO gains a key or correctness member.
/// </summary>
public sealed record StudentQuestionDto(
    Guid Id,
    int Position,
    QuestionType Type,
    string Text,
    decimal Points,
    Guid? ImageFileId,
    string? ImageAltText,
    IReadOnlyList<StudentOptionDto> Options);
