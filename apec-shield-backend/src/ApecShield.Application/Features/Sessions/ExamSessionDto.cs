using ApecShield.Domain.Sessions;

namespace ApecShield.Application.Features.Sessions;

/// <summary>A classroom session as its teacher sees it, with the lobby.</summary>
public sealed record ExamSessionDto(
    Guid Id,
    Guid TestId,
    string Room,
    ExamSessionStatus Status,
    bool IsPaused,
    int LateJoinCutoffMinutes,
    LateJoinTimeMode LateJoinTimeMode,
    DateTimeOffset? StartedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SessionParticipantDto> Participants);
