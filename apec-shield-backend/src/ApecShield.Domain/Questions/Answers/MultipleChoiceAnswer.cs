using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Answers;

public sealed record MultipleChoiceAnswer(IReadOnlyList<Guid> OptionIds) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.MultipleChoice;

    public override string? ValidateShape()
    {
        if (OptionIds is null || OptionIds.Count > DomainLimits.MaxOptions)
        {
            return "ANSWER_OPTIONS_INVALID";
        }

        return OptionIds.Distinct().Count() != OptionIds.Count ? "ANSWER_OPTIONS_DUPLICATE" : null;
    }
}
