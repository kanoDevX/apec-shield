namespace ApecShield.Domain.Questions.Answers;

public sealed record TrueFalseAnswer(bool Value) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.TrueFalse;

    public override string? ValidateShape() => null;
}
