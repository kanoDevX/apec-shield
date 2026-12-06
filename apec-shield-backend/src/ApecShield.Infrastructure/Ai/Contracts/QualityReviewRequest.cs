namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary><c>POST /v1/jobs/quality-review</c> (F23).</summary>
internal sealed record QualityReviewRequest(
    Guid JobId,
    string Language,
    string TestLanguage,
    int DurationMinutes,
    IReadOnlyList<ReviewQuestion> Questions,
    IReadOnlyList<ReviewItemStats>? ItemStats);
