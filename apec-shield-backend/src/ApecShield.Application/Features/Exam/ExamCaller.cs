using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// Who calls the exam engine: the student id (from the access token), the presented exam session
/// token (from the <c>as_exam</c> cookie) and keyed client metadata for anomaly signals.
/// </summary>
public sealed record ExamCaller(
    Guid StudentId,
    [property: Sensitive] string? SessionToken,
    string? IpHash = null,
    string? UserAgent = null);
