namespace ApecShield.Domain.Questions.Answers;

public sealed record NumericAnswer(decimal Value) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.Numeric;

    public override string? ValidateShape() => null;
}
