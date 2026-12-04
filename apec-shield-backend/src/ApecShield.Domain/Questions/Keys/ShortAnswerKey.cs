using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Keys;

/// <summary>Accepted answers of a short-answer question and how strictly they are compared.</summary>
/// <param name="Accepted">Accepted answers; any match gives full points.</param>
/// <param name="CaseSensitive">Compare letter case.</param>
/// <param name="IgnoreDiacritics">Ignore accents (also treats Ё as Е).</param>
/// <param name="IgnorePunctuation">Ignore punctuation (dashes count as spaces).</param>
/// <param name="TreatYoAsYe">Treat Ё and Е as the same letter (Russian convention, on by default).</param>
public sealed record ShortAnswerKey(
    IReadOnlyList<string> Accepted,
    bool CaseSensitive = false,
    bool IgnoreDiacritics = false,
    bool IgnorePunctuation = false,
    bool TreatYoAsYe = true)
    : AnswerKey
{
    public override string? Validate(QuestionType type)
    {
        if (type != QuestionType.ShortAnswer)
        {
            return "KEY_TYPE_MISMATCH";
        }

        if (Accepted is null || Accepted.Count == 0 || Accepted.Any(a => string.IsNullOrWhiteSpace(a)))
        {
            return "SHORT_ANSWER_ACCEPTED_REQUIRED";
        }

        return Accepted.Any(a => a.Length > DomainLimits.ShortAnswer) ? "SHORT_ANSWER_TOO_LONG" : null;
    }
}
