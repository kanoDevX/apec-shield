namespace ApecShield.Application.Features.Appeals;

public sealed record CreateAppealRequest(Guid QuestionId, string Text);
