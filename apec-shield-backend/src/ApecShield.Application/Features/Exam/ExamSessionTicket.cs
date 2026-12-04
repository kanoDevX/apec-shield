using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Exam;

/// <summary>The exam cookie to set: value <c>{attemptId}.{token}</c>, valid until <see cref="ExpiresAt"/>.</summary>
public sealed record ExamSessionTicket([property: Sensitive] string CookieValue, DateTimeOffset ExpiresAt);
