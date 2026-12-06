using System.Text.Json;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// The validated proposal stored as the job result: preview it with <c>POST /questions/calculated/preview</c>, then
/// save it as a new question. The source question is not changed.
/// </summary>
internal sealed record CalculatedDraft(Guid SourceQuestionId, string Text, JsonElement AnswerKey, string? Explanation,
    IReadOnlyList<string>? Warnings);
