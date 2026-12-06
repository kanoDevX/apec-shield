using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Generation options stored with the job until it is dispatched (<c>AiJob.ParametersJson</c>).</summary>
internal sealed record GenerationParameters(
    int Count,
    IReadOnlyList<QuestionType> Types,
    DifficultyMix DifficultyMix,
    string Language,
    string? TopicHint,
    string FileName,
    Guid? BankCategoryId = null);
