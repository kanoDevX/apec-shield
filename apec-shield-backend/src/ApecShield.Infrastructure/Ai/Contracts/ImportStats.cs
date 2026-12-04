namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Extraction statistics of an import.</summary>
internal sealed record ImportStats(int Pages, int Characters, int QuestionsFound, int Chunks);
