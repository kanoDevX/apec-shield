namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of essay assist.</summary>
internal sealed record EssayAssistResult(IReadOnlyList<EssayAssessment> Suggestions);
