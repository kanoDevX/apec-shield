using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Monitoring;

/// <summary>One row of the live monitor: an attempt that is running, paused, waiting for resume or just ended.</summary>
public sealed record LiveAttemptDto(
    Guid AttemptId,
    Guid StudentId,
    string FullName,
    string UserName,
    int AttemptNumber,
    AttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset DeadlineAt,
    int RemainingSeconds,
    int Answered,
    int QuestionCount,
    int ViolationCount,
    int WarningCount,
    bool CheatingSuspected,
    int RestoreCount,
    bool Online,
    DateTimeOffset? LastHeartbeatAt);
