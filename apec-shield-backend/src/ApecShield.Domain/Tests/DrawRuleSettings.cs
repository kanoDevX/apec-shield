using ApecShield.Domain.Questions;

namespace ApecShield.Domain.Tests;

/// <summary>
/// "Draw <see cref="Count"/> random questions from a bank category". The pool is the category (and its
/// subcategories when <see cref="IncludeSubcategories"/>), narrowed by <see cref="Difficulty"/> and by
/// <see cref="Tags"/> (a question must carry all of them). <see cref="PointsEach"/> overrides the points of
/// drawn questions; without it every question of the pool must have the same points.
/// <see cref="BalanceDifficulty"/> keeps the easy/medium/hard mix of each draw proportional to the pool.
/// </summary>
public sealed record DrawRuleSettings(
    Guid CategoryId,
    int Count,
    bool IncludeSubcategories = true,
    Difficulty? Difficulty = null,
    IReadOnlyList<string>? Tags = null,
    decimal? PointsEach = null,
    bool BalanceDifficulty = true);
