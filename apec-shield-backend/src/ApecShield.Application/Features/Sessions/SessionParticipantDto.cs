using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Sessions;

/// <summary>A student in the lobby, with the attempt the session started for them (if any).</summary>
public sealed record SessionParticipantDto(
    Guid StudentId,
    string FullName,
    string UserName,
    DateTimeOffset JoinedAt,
    bool Kicked,
    Guid? AttemptId,
    AttemptStatus? AttemptStatus);
