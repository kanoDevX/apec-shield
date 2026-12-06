namespace ApecShield.Application.Features.Ai;

/// <summary>Translate a whole test or some of its questions (F22). Only question content is sent.</summary>
public sealed record AiTranslateRequest(Guid? TestId, IReadOnlyList<Guid>? QuestionIds, string TargetLanguage);
