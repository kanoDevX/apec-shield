using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Exam;

/// <summary>Body of <c>POST /me/tests/{testId}/attempts</c>.</summary>
public sealed record StartAttemptRequest([property: Sensitive] string? AccessCode, ClientInfoDto? ClientInfo);
