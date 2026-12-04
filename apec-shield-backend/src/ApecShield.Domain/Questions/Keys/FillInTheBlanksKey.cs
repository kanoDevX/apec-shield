namespace ApecShield.Domain.Questions.Keys;

/// <summary>Blanks of a fill-in-the-blanks question and how strictly answers are compared.</summary>
/// <param name="Blanks">The blanks, each with accepted answers.</param>
/// <param name="CaseSensitive">Compare letter case.</param>
/// <param name="IgnoreDiacritics">Ignore accents (also treats Ё as Е).</param>
/// <param name="IgnorePunctuation">Ignore punctuation (dashes count as spaces).</param>
/// <param name="TreatYoAsYe">Treat Ё and Е as the same letter (Russian convention, on by default).</param>
public sealed record FillInTheBlanksKey(
    IReadOnlyList<BlankKey> Blanks,
    bool CaseSensitive = false,
    bool IgnoreDiacritics = false,
    bool IgnorePunctuation = false,
    bool TreatYoAsYe = true)
    : AnswerKey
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
