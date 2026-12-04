using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// Pre-exam check (F08): which start conditions fail right now, as stable codes (<c>TEST_NOT_AVAILABLE</c>,
/// <c>NO_ATTEMPTS_LEFT</c>, <c>NETWORK_NOT_ALLOWED</c>, <c>SESSION_REQUIRED</c>, …), so the page can explain before the
/// student tries. <c>AttemptsLeft</c> is <c>null</c> for practice tests (unlimited). The terms include the student's
/// overrides and accommodation.
/// </summary>
public sealed record EligibilityDto(
    bool Eligible,
    IReadOnlyList<string> Failures,
    TestKind Kind,
    bool RequiresAccessCode,
    bool RequiresSession,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int DurationMinutes,
    int? AttemptsLeft,
    Guid? ActiveAttemptId);
