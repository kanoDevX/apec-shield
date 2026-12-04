using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;

namespace ApecShield.Application.Features.Grading;

/// <summary>Scoring rules of PROJECT_SPEC §5. Pure: no I/O, no clock, deterministic.</summary>
public interface IGradingService
{
    /// <summary>Grades a student's answer (with real option / pair ids) against the question's key.</summary>
    QuestionGrade Grade(Question question, QuestionAnswer? answer);
}
