using System.Text.Json;
using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>A cohort pair as stored in a cohort report's <c>SignalsJson</c>: refs mapped back to attempt ids.</summary>
internal sealed record StoredCohortPair(
    Guid AttemptIdA,
    Guid AttemptIdB,
    RiskLevel Level,
    int SharedWrongAnswers,
    double SharedWrongRate,
    double AnswerSyncScore,
    double? EssaySimilarity,
    JsonElement? Evidence);
