namespace ApecShield.Domain.Questions;

/// <summary>Supported question types.</summary>
public enum QuestionType
{
    SingleChoice = 0,
    MultipleChoice = 1,
    TrueFalse = 2,
    ShortAnswer = 3,
    Numeric = 4,
    FillInTheBlanks = 5,
    Matching = 6,
    Ordering = 7,
    Essay = 8,

    /// <summary>Parametric: per-attempt variable values, answer computed by a formula.</summary>
    Calculated = 9,
}
