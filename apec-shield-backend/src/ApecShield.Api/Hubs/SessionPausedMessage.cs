namespace ApecShield.Api.Hubs;

/// <summary>
/// The classroom session was paused (questions hidden, timer frozen at <c>RemainingSeconds</c>) or resumed (new
/// <c>DeadlineAt</c>) by the teacher (F07).
/// </summary>
public sealed record SessionPausedMessage(Guid AttemptId, bool Paused, DateTimeOffset DeadlineAt, int RemainingSeconds);
