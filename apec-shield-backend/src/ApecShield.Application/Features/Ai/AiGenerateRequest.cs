using ApecShield.Application.Common;
using ApecShield.Application.Common.Results;
using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Ai;

/// <summary>
/// Form fields of <c>POST /ai/generate-questions</c> besides the lecture file (F21): the target is a draft test
/// (<see cref="TestId"/>) or a question bank category (<see cref="BankCategoryId"/>), exactly one of them.
/// </summary>
public sealed record AiGenerateRequest(
    Guid? TestId,
    Guid? BankCategoryId,
    int Count,
    IReadOnlyList<QuestionType> Types,
    DifficultyMix DifficultyMix,
    string? Language,
    string? TopicHint)
{
    public const int MaxCount = 50;
    public const int MaxTopicHint = 200;

    /// <summary>Question types the generator writes (calculated questions have their own helper).</summary>
    public static IReadOnlyList<QuestionType> Allowed { get; } =
        [.. Enum.GetValues<QuestionType>().Where(t => t != QuestionType.Calculated)];

    public IReadOnlyList<FieldError> Problems()
    {
        var problems = new List<FieldError>();
        if ((TestId is null) == (BankCategoryId is null))
        {
            problems.Add(new FieldError("testId", "AI_TARGET_REQUIRED"));
        }

        if (Count is < 1 or > MaxCount)
        {
            problems.Add(new FieldError("count", "OUT_OF_RANGE"));
        }

        if (Types.Count == 0 || Types.Any(t => !Allowed.Contains(t)) || Types.Distinct().Count() != Types.Count)
        {
            problems.Add(new FieldError("types", "INVALID"));
        }

        if (!DifficultyMix.IsValid)
        {
            problems.Add(new FieldError("difficultyMix", "AI_DIFFICULTY_MIX_INVALID"));
        }

        if (Language is not null && !LanguageCodes.IsSupported(Language))
        {
            problems.Add(new FieldError("language", "LANGUAGE_UNSUPPORTED"));
        }

        if (TopicHint is { Length: > MaxTopicHint } || (TopicHint?.Any(char.IsControl) ?? false))
        {
            problems.Add(new FieldError("topicHint", "INVALID"));
        }

        return problems;
    }
}
