namespace ApecShield.Domain.Questions.Keys;

public sealed record EssayKey(int MaxWords, string? Rubric = null) : AnswerKey
{
    public override string? Validate(QuestionType type)
    {
        if (type != QuestionType.Essay)
        {
            return "KEY_TYPE_MISMATCH";
        }

        return MaxWords is < 1 or > 2000 ? "ESSAY_MAX_WORDS_INVALID" : null;
    }
}
