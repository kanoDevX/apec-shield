namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>An answer as an opaque token (identical answers → identical tokens) and when it was given.</summary>
internal sealed record CohortAnswer(string QuestionRef, string AnswerToken, bool? IsCorrect, long AnsweredAtEpochMs);
