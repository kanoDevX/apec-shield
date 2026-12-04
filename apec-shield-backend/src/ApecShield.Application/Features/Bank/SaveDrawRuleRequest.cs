using ApecShield.Domain.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>"Draw <see cref="Count"/> random questions from a category" (see <c>DrawRuleSettings</c>).</summary>
public sealed record SaveDrawRuleRequest(
    Guid CategoryId,
    int Count,
    bool IncludeSubcategories = true,
    Difficulty? Difficulty = null,
    IReadOnlyList<string>? Tags = null,
    decimal? PointsEach = null,
    bool BalanceDifficulty = true);
