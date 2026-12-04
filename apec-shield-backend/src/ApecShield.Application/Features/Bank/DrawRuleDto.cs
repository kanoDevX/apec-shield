using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>
/// A draw rule with its current pool size (questions available now, minus fixed questions of the test).
/// <see cref="Warning"/> is <c>DRAW_POOL_SMALL</c> when the pool is smaller than twice the count (sets overlap a lot).
/// </summary>
public sealed record DrawRuleDto(
    Guid Id,
    Guid CategoryId,
    string? CategoryName,
    int Count,
    bool IncludeSubcategories,
    Difficulty? Difficulty,
    IReadOnlyList<string> Tags,
    decimal? PointsEach,
    bool BalanceDifficulty,
    int OrderIndex,
    int PoolSize,
    string? Warning);
