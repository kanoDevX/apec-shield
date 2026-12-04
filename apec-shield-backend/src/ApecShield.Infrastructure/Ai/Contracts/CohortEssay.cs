namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Essay text for the local similarity comparison in the AI service.</summary>
internal sealed record CohortEssay(string AttemptRef, string QuestionRef, string Text);
