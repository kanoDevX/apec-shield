namespace ApecShield.Application.Features.Gradebook;

public sealed record StudentGradeItemDto(Guid TestId, string Title, decimal Weight, decimal? Percent, string? Letter, DateTimeOffset PublishedAt);
