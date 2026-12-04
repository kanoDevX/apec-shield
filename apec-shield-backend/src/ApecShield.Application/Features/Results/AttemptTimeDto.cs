using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Results;

/// <summary>Clock of an attempt after a teacher action.</summary>
public sealed record AttemptTimeDto(Guid AttemptId, AttemptStatus Status, DateTimeOffset DeadlineAt, int RemainingSeconds);
