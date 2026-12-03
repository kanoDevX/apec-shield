namespace ApecShield.Domain.Questions.Keys;

public sealed record MatchingKey(IReadOnlyList<MatchingPair> Pairs) : AnswerKey
{
    public override string? Validate(QuestionType type)
    {
        if (type != QuestionType.Matching)
        {
            return "KEY_TYPE_MISMATCH";
        }

        if (Pairs is null || Pairs.Count < 2)
        {
            return "MATCHING_PAIRS_REQUIRED";
        }

        if (Pairs.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != Pairs.Count)
        {
            return "MATCHING_PAIR_ID_DUPLICATE";
        }

        return Pairs.Any(p => string.IsNullOrWhiteSpace(p.Left) || string.IsNullOrWhiteSpace(p.Right))
            ? "MATCHING_PAIR_TEXT_REQUIRED"
            : null;
    }
}
