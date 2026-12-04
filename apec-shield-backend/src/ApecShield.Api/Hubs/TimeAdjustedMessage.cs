namespace ApecShield.Api.Hubs;

/// <summary>The deadline changed (teacher added time, or the attempt resumed).</summary>
public sealed record TimeAdjustedMessage(Guid AttemptId, DateTimeOffset DeadlineAt);
