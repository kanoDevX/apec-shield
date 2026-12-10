namespace ApecShield.Domain.Ai;

public enum AiJobType
{
    QuestionImport = 0,
    AttemptAnalysis = 1,
    CohortAnalysis = 2,

    /// <summary>Draft questions generated from lecture material.</summary>
    QuestionGeneration = 3,

    /// <summary>Questions translated between en/ru/kk.</summary>
    Translation = 4,

    /// <summary>Quality review of a test.</summary>
    QualityReview = 5,

    /// <summary>Suggested essay grades (off by default).</summary>
    EssayAssist = 6,

    /// <summary>A proposed calculated definition for a numeric question.</summary>
    CalculatedVariants = 7,
}
