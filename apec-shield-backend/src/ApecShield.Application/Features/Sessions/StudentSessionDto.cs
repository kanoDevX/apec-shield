using ApecShield.Domain.Sessions;

namespace ApecShield.Application.Features.Sessions;

/// <summary>The student's view of the session they joined: wait in the lobby until <c>Running</c>, then start.</summary>
public sealed record StudentSessionDto(
    Guid SessionId,
    Guid TestId,
    string TestTitle,
    string Room,
    ExamSessionStatus Status,
    bool IsPaused,
    DateTimeOffset? StartedAt,
    Guid? AttemptId);
