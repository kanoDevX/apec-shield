using System.Net;
using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// Who calls the exam engine: the student id (from the access token), the presented exam session
/// token (from the <c>as_exam</c> cookie) and keyed client metadata for anomaly signals. <c>Address</c> is the
/// client address after the forwarded-headers middleware (known proxies only); it is used for the network
/// restriction (F08) and never stored or logged.
/// </summary>
public sealed record ExamCaller(
    Guid StudentId,
    [property: Sensitive] string? SessionToken,
    string? IpHash = null,
    string? UserAgent = null,
    [property: Sensitive] IPAddress? Address = null);
