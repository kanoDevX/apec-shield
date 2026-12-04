using System.Text.Json;
using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Two attempts with suspiciously similar answers or timing.</summary>
internal sealed record CohortPair(
    string AttemptRefA,
    string AttemptRefB,
    RiskLevel Level,
    int SharedWrongAnswers,
    double SharedWrongRate,
    double AnswerSyncScore,
    double? EssaySimilarity = null,
    JsonElement? Evidence = null);
