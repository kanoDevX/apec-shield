using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Answers;

/// <summary>Option ids in the order chosen by the student.</summary>
public sealed record OrderingAnswer(IReadOnlyList<Guid> OptionIds) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.Ordering;

    public override string? ValidateShape()
    {
        if (OptionIds is null || OptionIds.Count > DomainLimits.MaxOptions)
        {
            return "ANSWER_OPTIONS_INVALID";
        }

        return OptionIds.Distinct().Count() != OptionIds.Count ? "ANSWER_OPTIONS_DUPLICATE" : null;
    }
}
