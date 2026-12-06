using System.Text.Json;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One question of a quality review (F23).</summary>
internal sealed record ReviewQuestion(
    string QuestionRef,
    int Position,
    QuestionType Type,
    string Text,
    decimal Points,
    Difficulty Difficulty,
    IReadOnlyList<DraftOption>? Options,
    JsonElement? AnswerKey,
    string? Explanation);
