namespace ApecShield.Domain.Questions.Keys;

/// <summary>
/// Key for SingleChoice, MultipleChoice and Ordering: correctness lives on the options; this record
/// only carries scoring settings.
/// </summary>
public sealed record ChoiceKey(bool AllOrNothing = false, bool PartialOrdering = false) : AnswerKey
{
    public override string? Validate(QuestionType type) =>
        QuestionTypeRules.UsesOptions(type) ? null : "KEY_TYPE_MISMATCH";
}
