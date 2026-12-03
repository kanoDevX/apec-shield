namespace ApecShield.Domain.Questions.Answers;

/// <summary>Left pair id → id of the pair whose right side the student chose.</summary>
public sealed record MatchingAnswer(IReadOnlyDictionary<string, string> Pairs) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.Matching;

    public override string? ValidateShape() =>
        Pairs is null || Pairs.Count > 50 || Pairs.Any(p => p.Key.Length > 32 || p.Value is null || p.Value.Length > 32)
            ? "ANSWER_PAIRS_INVALID"
            : null;
}
