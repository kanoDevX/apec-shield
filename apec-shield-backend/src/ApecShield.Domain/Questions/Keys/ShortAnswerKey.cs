using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Keys;

public sealed record ShortAnswerKey(IReadOnlyList<string> Accepted, bool CaseSensitive = false, bool IgnoreDiacritics = false)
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
