using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Timing and outcome of one question of the analysed attempt; offsets are ms after the attempt started.
/// <c>TimeLimitMs</c> is the question's own limit when one applied (F06): a fast answer under a short limit is expected.
/// Every variant of a calculated question is the same question (one <c>QuestionRef</c>).
/// </summary>
internal sealed record AnalysisQuestion(
    string QuestionRef,
    int Position,
    QuestionType Type,
    Difficulty Difficulty,
    int WordCount,
    int OptionCount,
    decimal Points,
    bool? IsCorrect,
    decimal? PointsAwarded,
    long TotalTimeMs,
    int VisitCount,
    int AnswerChangeCount,
    long? FirstViewedOffsetMs,
    long? AnsweredOffsetMs,
    long? TimeLimitMs = null);
