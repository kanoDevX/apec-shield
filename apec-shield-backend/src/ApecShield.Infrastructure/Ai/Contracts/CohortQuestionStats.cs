namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Time quartiles and the share of correct answers of one question across the cohort.</summary>
internal sealed record CohortQuestionStats(
    string QuestionRef,
    long MedianTimeMs,
    long P25TimeMs,
    long P75TimeMs,
    double CorrectRate);
