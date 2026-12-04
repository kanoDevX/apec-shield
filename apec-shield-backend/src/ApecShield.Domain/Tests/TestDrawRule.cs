using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;

namespace ApecShield.Domain.Tests;

/// <summary>A random-draw rule of a test (see <see cref="DrawRuleSettings"/>). Changed only while the test is a draft.</summary>
public sealed class TestDrawRule : Entity
{
    private TestDrawRule()
    {
        Tags = [];
    }

    public Guid TestId { get; private set; }

    public Guid CategoryId { get; private set; }

    public bool IncludeSubcategories { get; private set; }

    public Difficulty? Difficulty { get; private set; }

    public IReadOnlyList<string> Tags { get; private set; }

    public int Count { get; private set; }

    public decimal? PointsEach { get; private set; }

    public bool BalanceDifficulty { get; private set; }

    public int OrderIndex { get; private set; }

    /// <summary>Points of each drawn question, fixed at publish (<see cref="PointsEach"/> or the pool's common points).</summary>
    public decimal? ResolvedPoints { get; private set; }

    public decimal? EffectivePoints => PointsEach ?? ResolvedPoints;

    internal static TestDrawRule Create(DrawRuleSettings settings, int orderIndex)
    {
        var rule = new TestDrawRule { OrderIndex = orderIndex };
        rule.Apply(settings);
        return rule;
    }

    internal void Update(DrawRuleSettings settings) => Apply(settings);

    internal void MoveTo(int orderIndex) => OrderIndex = orderIndex;

    internal void Resolve(decimal points) => ResolvedPoints = points;

    internal void ClearResolution() => ResolvedPoints = null;

    public DrawRuleSettings ToSettings() =>
        new(CategoryId, Count, IncludeSubcategories, Difficulty, Tags, PointsEach, BalanceDifficulty);

    private void Apply(DrawRuleSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Guard.That(settings.Count is >= 1 and <= DomainLimits.MaxDrawCount, "DRAW_COUNT_INVALID");
        Guard.That(settings.PointsEach is null or (> 0 and <= 1000), "DRAW_POINTS_INVALID");
        Guard.That(settings.Difficulty is null || Enum.IsDefined(settings.Difficulty.Value), "DRAW_DIFFICULTY_INVALID");
        CategoryId = Guard.NotEmpty(settings.CategoryId, "DRAW_CATEGORY_REQUIRED");
        IncludeSubcategories = settings.IncludeSubcategories;
        Difficulty = settings.Difficulty;
        Tags = BankQuestionTag.NormalizeAll(settings.Tags);
        Count = settings.Count;
        PointsEach = settings.PointsEach;
        BalanceDifficulty = settings.BalanceDifficulty;
    }
}
