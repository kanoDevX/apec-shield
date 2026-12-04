using ApecShield.Application.Features.Results;
using ApecShield.Domain.Integrity;

namespace ApecShield.Application.Features.Ai;

/// <summary>An integrity report with what it is about. Advisory only — never shown to students.</summary>
public sealed record IntegrityReportDetailDto(
    Guid TestId,
    Guid? AttemptId,
    IntegrityReportKind Kind,
    Guid? SourceJobId,
    IntegrityReportDto Report);
