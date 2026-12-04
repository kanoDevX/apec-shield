using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Monitoring;

/// <summary>The attempt left the running state (submitted, timed out, terminated, force-ended, voided).</summary>
public sealed record AttemptEndedMessage(Guid AttemptId, AttemptStatus Status, string? Reason, decimal? Percent);
