namespace ApecShield.Application.Features.Questions;

public sealed record ReorderQuestionsRequest(IReadOnlyList<Guid> QuestionIds);
