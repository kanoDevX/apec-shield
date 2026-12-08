namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// <c>POST /v1/jobs/quality-review</c> (F23). <see cref="ShuffleOptions"/> tells the AI service whether a position
/// bias of the correct options can matter (it cannot when the options are shuffled for every student).
/// </summary>
internal sealed record QualityReviewRequest(
    Guid JobId,
    string Language,
    string TestLanguage,
    int DurationMinutes,
    IReadOnlyList<ReviewQuestion> Questions,
    IReadOnlyList<ReviewItemStats>? ItemStats,
    bool ShuffleOptions);
