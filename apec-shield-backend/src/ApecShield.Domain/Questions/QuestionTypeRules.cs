namespace ApecShield.Domain.Questions;

/// <summary>Static facts about question types.</summary>
public static class QuestionTypeRules
{
    /// <summary>Types whose correct answer is expressed through <see cref="QuestionOption"/> rows.</summary>
    public static bool UsesOptions(QuestionType type) =>
        type is QuestionType.SingleChoice or QuestionType.MultipleChoice or QuestionType.Ordering;

    public static bool IsAutoGraded(QuestionType type) => type != QuestionType.Essay;
}
