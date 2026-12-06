namespace ApecShield.Domain.Ai;

public enum AiJobType
{
    QuestionImport = 0,
    AttemptAnalysis = 1,
    CohortAnalysis = 2,

    /// <summary>Draft questions generated from lecture material (F21).</summary>
    QuestionGeneration = 3,

    /// <summary>Questions translated between en/ru/kk (F22).</summary>
    Translation = 4,

    /// <summary>Quality review of a test (F23).</summary>
    QualityReview = 5,

    /// <summary>Suggested essay grades (F24, off by default).</summary>
    EssayAssist = 6,

    /// <summary>A proposed calculated definition for a numeric question (F05 helper).</summary>
    CalculatedVariants = 7,
}
