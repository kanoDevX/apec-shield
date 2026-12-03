namespace ApecShield.Domain.Questions.Answers;

public sealed record SingleChoiceAnswer(Guid OptionId) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.SingleChoice;

    public override string? ValidateShape() => OptionId == Guid.Empty ? "ANSWER_OPTION_REQUIRED" : null;
}
