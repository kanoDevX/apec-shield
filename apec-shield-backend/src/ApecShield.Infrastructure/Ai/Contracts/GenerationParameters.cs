using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Generation options stored with the job until it is dispatched (<c>AiJob.ParametersJson</c>). Nullable values need a
/// default: <see cref="AiJson.Options"/> omits nulls when writing and treats constructor parameters without one as required.
/// </summary>
internal sealed record GenerationParameters(
    int Count,
    IReadOnlyList<QuestionType> Types,
    DifficultyMix DifficultyMix,
    string Language,
    string FileName,
    string? TopicHint = null,
    Guid? BankCategoryId = null);
