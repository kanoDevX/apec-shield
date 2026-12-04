namespace ApecShield.Application.Features.Exam;

/// <summary>Settings the exam hub needs for an accepted connection.</summary>
public sealed record ExamConnectionInfo(
    Guid AttemptId,
    bool RequireFullscreen,
    int HeartbeatTimeoutSeconds,
    DateTimeOffset DeadlineAt,
    Guid TestId);
