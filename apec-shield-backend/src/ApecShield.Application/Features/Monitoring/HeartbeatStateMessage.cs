namespace ApecShield.Application.Features.Monitoring;

/// <summary>Whether the student's exam client is currently connected.</summary>
public sealed record HeartbeatStateMessage(Guid AttemptId, bool Online, DateTimeOffset At);
