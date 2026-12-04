namespace ApecShield.Application.Features.Monitoring;

/// <summary>Answer progress of a running attempt (sent at most once per few seconds per attempt).</summary>
public sealed record AttemptProgressMessage(Guid AttemptId, int Answered, int QuestionCount, int? CurrentPosition);
