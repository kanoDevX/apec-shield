using ApecShield.Domain.Appeals;

namespace ApecShield.Application.Features.Appeals;

/// <summary>An appeal as its student sees it (no teacher identity).</summary>
public sealed record StudentAppealDto(
    Guid Id,
    Guid QuestionId,
    string Text,
    AppealStatus Status,
    string? Reply,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt,
    decimal? PointsBefore,
    decimal? PointsAfter);
