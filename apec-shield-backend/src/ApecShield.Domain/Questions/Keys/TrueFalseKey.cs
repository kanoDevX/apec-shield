namespace ApecShield.Domain.Questions.Keys;

public sealed record TrueFalseKey(bool Value) : AnswerKey
{
    public override string? Validate(QuestionType type) =>
        type == QuestionType.TrueFalse ? null : "KEY_TYPE_MISMATCH";
}
