using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Body of <c>POST /v1/jobs/attempt-analysis</c> (spec §12.5). Pseudonymized: refs, numbers and enum names only —
/// no ids (except the shared job id), names, logins, IP addresses or answer text.
/// </summary>
internal sealed record AttemptAnalysisRequest(
    Guid JobId,
    string AttemptRef,
    string TestRef,
    string Language,
    AttemptStatus Status,
    int DurationLimitSeconds,
    int UsedSeconds,
    IReadOnlyList<AnalysisQuestion> Questions,
    IReadOnlyList<AnalysisVisit> Visits,
    IReadOnlyList<AnalysisViolation> Violations,
    CohortBaseline Cohort);
