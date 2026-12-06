using System.Text.Json;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Result of calculated variants: a question text with <c>{name}</c> placeholders and a calculated answer key
/// (variables, formula, tolerance, unit) in the shape of spec §5.
/// </summary>
internal sealed record CalculatedProposal(string Text, JsonElement AnswerKey, string? Explanation = null,
    IReadOnlyList<string>? Warnings = null);
