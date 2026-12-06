using System.Text.Json;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Content of one question to translate; <see cref="ClientRef"/> is its pseudonymous ref (<c>q_…</c>).</summary>
internal sealed record TranslationQuestion(
    string ClientRef,
    QuestionType Type,
    string Text,
    IReadOnlyList<string>? Options,
    JsonElement? AnswerKey,
    string? Explanation);
