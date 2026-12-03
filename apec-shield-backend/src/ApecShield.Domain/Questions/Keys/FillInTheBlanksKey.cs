namespace ApecShield.Domain.Questions.Keys;

public sealed record FillInTheBlanksKey(IReadOnlyList<BlankKey> Blanks, bool CaseSensitive = false) : AnswerKey
{
    public override string? Validate(QuestionType type)
    {
        if (type != QuestionType.FillInTheBlanks)
        {
            return "KEY_TYPE_MISMATCH";
        }

        if (Blanks is null || Blanks.Count == 0)
        {
            return "BLANKS_REQUIRED";
        }

        if (Blanks.Select(b => b.Id).Distinct(StringComparer.Ordinal).Count() != Blanks.Count)
        {
            return "BLANK_ID_DUPLICATE";
        }

        return Blanks.Any(b => string.IsNullOrWhiteSpace(b.Id) || b.Accepted is null || b.Accepted.Count == 0)
            ? "BLANK_ACCEPTED_REQUIRED"
            : null;
    }
}
