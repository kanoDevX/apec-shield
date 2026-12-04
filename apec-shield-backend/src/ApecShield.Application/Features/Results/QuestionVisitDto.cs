namespace ApecShield.Application.Features.Results;

/// <summary>One stay on a question (visit timeline), server-timed.</summary>
public sealed record QuestionVisitDto(int Position, Guid QuestionId, DateTimeOffset EnteredAt, DateTimeOffset? LeftAt, long? DurationMs);
