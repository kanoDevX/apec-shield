using ApecShield.Application.Features.Questions;

namespace ApecShield.Application.Features.Ai;

/// <summary>
/// The reviewed translation (F22): creates a new draft test in the target language with these questions (marked
/// <c>AiTranslated</c>). The source test is never changed.
/// </summary>
public sealed record CreateTranslatedTestRequest(string? Title, IReadOnlyList<SaveQuestionRequest> Questions);
