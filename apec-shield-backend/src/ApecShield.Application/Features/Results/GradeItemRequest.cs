namespace ApecShield.Application.Features.Results;

/// <summary>Points (and an optional comment) a teacher gives for one question of an attempt.</summary>
public sealed record GradeItemRequest(Guid QuestionId, decimal Points, string? Comment);
