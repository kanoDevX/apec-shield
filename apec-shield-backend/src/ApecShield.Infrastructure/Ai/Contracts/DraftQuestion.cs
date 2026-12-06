using System.Text.Json;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One detected (import), generated (F21, with <see cref="SourceQuote"/>) or translated (F22) question. <see cref="AnswerKey"/> follows the answer-key shapes of spec §5 for non-choice types.</summary>
internal sealed record DraftQuestion(
    string ClientRef,
    QuestionType Type,
    string Text,
    decimal Points,
    Difficulty Difficulty,
    string AnswerSource,
    double Confidence,
    IReadOnlyList<DraftOption>? Options = null,
    JsonElement? AnswerKey = null,
    string? Explanation = null,
    IReadOnlyList<string>? Warnings = null,
    int? SourcePage = null,
    string? SourceQuote = null,
    string? BloomLevel = null);
