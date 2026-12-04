using ApecShield.Domain.Attempts;
using ApecShield.Domain.Integrity;

namespace ApecShield.Application.Features.Results;

/// <summary>
/// One assigned student on a test's results page, with their latest counted attempt (<c>null</c>
/// attempt fields = not started). <c>Flagged</c>: a terminating violation happened (red badge). <c>Adjustment</c>:
/// accommodation / override applied to the attempt, e.g. "+50 % time, override" (F09).
/// </summary>
public sealed record TestResultRowDto(
    Guid StudentId,
    string FullName,
    string UserName,
    int AttemptCount,
    Guid? AttemptId,
    int? AttemptNumber,
    AttemptStatus? Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? EndedAt,
    int? DurationSeconds,
    decimal? Score,
    decimal? MaxScore,
    decimal? Percent,
    bool? Passed,
    GradingStatus? GradingStatus,
    int ViolationCount,
    int WarningCount,
    bool Flagged,
    int RestoreCount,
    RiskLevel? RiskLevel,
    int? RiskScore,
    TeacherVerdict? Verdict,
    string? Adjustment = null);
