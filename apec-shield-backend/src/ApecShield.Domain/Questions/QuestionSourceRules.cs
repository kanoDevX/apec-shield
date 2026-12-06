namespace ApecShield.Domain.Questions;

public static class QuestionSourceRules
{
    /// <summary>Sources that are AI-created; the UI discloses them and keeps the AI confidence.</summary>
    public static IReadOnlyList<QuestionSource> Ai { get; } = [QuestionSource.AiImport, QuestionSource.AiGenerated, QuestionSource.AiTranslated];

    public static bool IsAi(this QuestionSource source) =>
        source is QuestionSource.AiImport or QuestionSource.AiGenerated or QuestionSource.AiTranslated;
}
