namespace ApecShield.Application.Features.Questions;

/// <summary>All-or-nothing insert, used by the AI import "Insert" action (questions are marked <c>AiImport</c>).</summary>
public sealed record BulkQuestionsRequest(IReadOnlyList<SaveQuestionRequest> Questions);
