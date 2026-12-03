using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions;

/// <summary>An option of a choice or ordering question. <see cref="IsCorrect"/> is never sent to students.</summary>
public sealed class QuestionOption : Entity
{
    private QuestionOption()
    {
        Text = string.Empty;
    }

    public Guid QuestionId { get; private set; }

    public string Text { get; private set; }

    public bool IsCorrect { get; private set; }

    /// <summary>Display order; for <see cref="QuestionType.Ordering"/> it is the correct order.</summary>
    public int OrderIndex { get; private set; }

    internal static QuestionOption Create(string text, bool isCorrect, int orderIndex) => new()
    {
        Text = Guard.NotBlank(text, "OPTION_TEXT_INVALID", DomainLimits.OptionText),
        IsCorrect = isCorrect,
        OrderIndex = orderIndex,
    };
}
