namespace ApecShield.Api.Hubs;

/// <summary>
/// The classroom session was paused (questions hidden, timer frozen at <c>RemainingSeconds</c>) or resumed (new
/// <c>DeadlineAt</c>) by the teacher. <c>Reason</c> is the teacher's optional note, shown while paused.
/// </summary>
public sealed record SessionPausedMessage(Guid AttemptId, bool Paused, DateTimeOffset DeadlineAt, int RemainingSeconds, string? Reason);
