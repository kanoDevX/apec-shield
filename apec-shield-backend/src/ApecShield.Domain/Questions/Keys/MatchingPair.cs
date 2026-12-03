namespace ApecShield.Domain.Questions.Keys;

/// <summary>A correct left→right pair. Students see the right sides shuffled and answer with pair ids.</summary>
public sealed record MatchingPair(string Id, string Left, string Right);
