using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.StudentResults;

/// <summary>
/// One question of the student's own post-exam review (<c>ScoreAndReview</c>, after the window closed).
/// <c>CorrectAnswer</c> is the answer key; essays never reveal their rubric.
/// </summary>
public sealed record ReviewQuestionDto(
    int Position,
    QuestionType Type,
    string Text,
    decimal Points,
    decimal? PointsAwarded,
    bool? IsCorrect,
    QuestionAnswer? YourAnswer,
    AnswerKey? CorrectAnswer,
    IReadOnlyList<ReviewOptionDto> Options,
    string? Explanation,
    string? TeacherComment);
