namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Body of <c>POST /v1/jobs/cohort-analysis</c> (spec §12.6). Answers are opaque tokens; essay texts are the only
/// free text and the AI service compares them locally (never sent to OpenRouter).
/// </summary>
internal sealed record CohortAnalysisRequest(
    Guid JobId,
    string TestRef,
    string Language,
    IReadOnlyList<CohortAttempt> Attempts,
    IReadOnlyList<CohortEssay> Essays);
