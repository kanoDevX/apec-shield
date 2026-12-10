using System.Text.Json;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One detected (import), generated (with <see cref="SourceQuote"/>) or translated question. <see cref="AnswerKey"/> follows the answer-key shapes for non-choice types.</summary>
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
