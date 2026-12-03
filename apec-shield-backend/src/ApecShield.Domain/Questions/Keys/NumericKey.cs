namespace ApecShield.Domain.Questions.Keys;

public sealed record NumericKey(decimal Value, decimal Tolerance = 0, string? Unit = null) : AnswerKey
{
    public override string? Validate(QuestionType type)
    {
        if (type != QuestionType.Numeric)
        {
            return "KEY_TYPE_MISMATCH";
        }

        return Tolerance < 0 ? "NUMERIC_TOLERANCE_NEGATIVE" : null;
    }
}
