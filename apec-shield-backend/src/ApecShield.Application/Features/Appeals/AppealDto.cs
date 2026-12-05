using ApecShield.Domain.Appeals;

namespace ApecShield.Application.Features.Appeals;

/// <summary>An appeal as teachers see it.</summary>
public sealed record AppealDto(
    Guid Id,
    Guid AttemptId,
    Guid TestId,
    Guid QuestionId,
    int? QuestionPosition,
    Guid StudentId,
    string StudentName,
    string Text,
    AppealStatus Status,
    string? Reply,
    string? ResolvedByName,
    DateTimeOffset? ResolvedAt,
    decimal? PointsBefore,
    decimal? PointsAfter,
    DateTimeOffset CreatedAt);
