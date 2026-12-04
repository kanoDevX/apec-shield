using ApecShield.Domain.Integrity;

namespace ApecShield.Application.Features.Results;

/// <summary>Advisory AI integrity analysis of an attempt (staff only) and the teacher's verdict.</summary>
public sealed record IntegrityReportDto(
    Guid Id,
    int RiskScore,
    RiskLevel RiskLevel,
    string SummaryText,
    string SignalsJson,
    string? ModelUsed,
    DateTimeOffset GeneratedAt,
    TeacherVerdict Verdict,
    string? TeacherNote,
    DateTimeOffset? ReviewedAt);
