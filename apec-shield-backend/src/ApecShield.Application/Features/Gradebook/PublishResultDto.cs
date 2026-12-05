namespace ApecShield.Application.Features.Gradebook;

public sealed record PublishResultDto(Guid TestId, DateTimeOffset? GradesPublishedAt, int NotifiedStudents);
