using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary><c>meta</c> part of <c>POST /v1/jobs/question-generation</c> (spec §13.3, F21).</summary>
internal sealed record GenerationMeta(
    Guid JobId,
    string Language,
    int Count,
    IReadOnlyList<QuestionType> Types,
    DifficultyMix DifficultyMix,
    string? TopicHint,
    string FileName);
