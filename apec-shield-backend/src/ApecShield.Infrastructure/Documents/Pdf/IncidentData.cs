using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Documents.Pdf;

internal sealed record IncidentData(
    string Student,
    string UserName,
    string? Group,
    string Module,
    string Test,
    int AttemptNumber,
    RecordStatus Status,
    string? EndReason,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int ViolationCount,
    IReadOnlyList<TimelineEntry> Timeline,
    AiIntegritySummary? Ai,
    TeacherVerdict Verdict,
    string? VerdictNote);
