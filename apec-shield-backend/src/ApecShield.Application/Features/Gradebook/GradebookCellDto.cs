namespace ApecShield.Application.Features.Gradebook;

public sealed record GradebookCellDto(Guid TestId, decimal? Percent, string? Letter, int AttemptCount, IReadOnlyList<GradeBadge> Badges);
