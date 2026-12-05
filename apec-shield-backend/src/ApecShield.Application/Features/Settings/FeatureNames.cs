namespace ApecShield.Application.Features.Settings;

/// <summary>Feature flags (F17) and their defaults.</summary>
public static class FeatureNames
{
    public const string AiQuestionGeneration = "AiQuestionGeneration";
    public const string AiTranslation = "AiTranslation";
    public const string AiQualityReview = "AiQualityReview";
    public const string AiEssayAssist = "AiEssayAssist";
    public const string ExamSessions = "ExamSessions";
    public const string QtiImport = "QtiImport";
    public const string EmailNotifications = "EmailNotifications";

    /// <summary>Error code of a request to a switched-off feature (403).</summary>
    public const string DisabledCode = "FEATURE_DISABLED";

    public static IReadOnlyDictionary<string, bool> Defaults { get; } = new Dictionary<string, bool>(StringComparer.Ordinal)
    {
        [AiQuestionGeneration] = true,
        [AiTranslation] = true,
        [AiQualityReview] = true,
        [AiEssayAssist] = false,
        [ExamSessions] = true,
        [QtiImport] = true,
        [EmailNotifications] = false,
    };
}
