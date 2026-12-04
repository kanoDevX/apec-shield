using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Monitoring;

/// <summary>A stored violation event, pushed to the teacher's monitor.</summary>
public sealed record LiveViolationMessage(Guid AttemptId, ViolationType Type, ViolationAction Action, DateTimeOffset At);
