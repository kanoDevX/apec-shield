using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Questions;

/// <summary>
/// All-or-nothing insert, used by the "Insert" action of AI drafts. <see cref="Source"/> discloses where the questions
/// came from: <c>AiImport</c> (default), <c>AiGenerated</c> or <c>AiTranslated</c> (BE15) — AI sources only.
/// </summary>
public sealed record BulkQuestionsRequest(IReadOnlyList<SaveQuestionRequest> Questions, QuestionSource Source = QuestionSource.AiImport);
