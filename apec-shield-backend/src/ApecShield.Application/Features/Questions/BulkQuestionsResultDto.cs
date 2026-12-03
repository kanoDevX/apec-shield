namespace ApecShield.Application.Features.Questions;

public sealed record BulkQuestionsResultDto(IReadOnlyList<Guid> CreatedIds);
