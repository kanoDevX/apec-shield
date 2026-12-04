using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>State of a running attempt for the progress grid and after a reconnect.</summary>
public sealed record AttemptStateDto(
    Guid AttemptId,
    AttemptStatus Status,
    DateTimeOffset ServerNow,
    DateTimeOffset DeadlineAt,
    int QuestionCount,
    IReadOnlyList<int> AnsweredPositions,
    int? CurrentPosition,
    NavigationMode NavigationMode,
    int WarningsUsed,
    int MaxWarnings);
