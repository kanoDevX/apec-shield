using ApecShield.Application.Common.Results;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Bank;

/// <summary>
/// Resolves the pools of a test's draw rules against the bank (what the teacher can read now) and checks that
/// every attempt can be served: each rule alone, and every combination of rules sharing questions (Hall's
/// condition — a question is drawn at most once per attempt), has enough distinct questions.
/// </summary>
internal sealed class DrawPoolResolver(ApecShieldDbContext db, IBankAccessPolicy access)
{
    public const string PoolTooSmallCode = "DRAW_POOL_TOO_SMALL";
    public const string PoolSmallWarning = "DRAW_POOL_SMALL";
    private const int BatchSize = 500;

    public async Task<IReadOnlyList<RulePool>> CandidatesAsync(Test test, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(test);
        var fixedBankIds = test.FixedQuestions.Where(q => q.BankQuestionId is not null).Select(q => q.BankQuestionId!.Value).ToHashSet();
        var pools = new List<RulePool>();
        foreach (var (rule, index) in test.DrawRules.OrderBy(r => r.OrderIndex).Select((r, i) => (r, i)))
        {
            pools.Add(await CandidatesAsync(rule, index, fixedBankIds, cancellationToken));
        }

        return pools;
    }

    /// <summary>Every reason the rules cannot be served, with the numbers (<c>available</c>, <c>required</c>).</summary>
    public static List<FieldError> Problems(IReadOnlyList<RulePool> pools)
    {
        ArgumentNullException.ThrowIfNull(pools);
        var problems = new List<FieldError>();
        foreach (var pool in pools)
        {
            var field = $"drawRules[{pool.Index}]";
            if (!pool.CategoryFound)
            {
                problems.Add(new FieldError(field, BankCategoryService.NotFoundCode));
            }
            else if (pool.Truncated)
            {
                problems.Add(new FieldError(field, "DRAW_POOL_TOO_LARGE", Numbers(DomainLimits.MaxDrawPoolSize, pool.Rule.Count)));
            }
            else if (pool.Candidates.Count < pool.Rule.Count)
            {
                problems.Add(new FieldError(field, PoolTooSmallCode, Numbers(pool.Candidates.Count, pool.Rule.Count)));
            }
        }

        if (problems.Count == 0 && OverlapShortfall(pools) is { } shortfall)
        {
            problems.Add(new FieldError("drawRules", "DRAW_POOLS_OVERLAP", Numbers(shortfall.Available, shortfall.Required)));
        }

        return problems;
    }

    /// <summary><c>DRAW_POOL_SMALL</c> when a pool has fewer than twice the drawn questions (students get similar sets).</summary>
    public static string? Warning(RulePool pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        return pool.CategoryFound && pool.Candidates.Count >= pool.Rule.Count && pool.Candidates.Count < 2 * pool.Rule.Count
            ? PoolSmallWarning
            : null;
    }

    /// <summary>Loads the current versions of all candidates as the pools to freeze into the test.</summary>
    public async Task<IReadOnlyList<DrawPool>> LoadAsync(IReadOnlyList<RulePool> pools, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pools);
        var versionIds = pools.SelectMany(p => p.Candidates).Select(c => c.VersionId).Distinct().ToList();
        var versions = new Dictionary<Guid, Domain.Bank.BankQuestionVersion>();
        foreach (var batch in versionIds.Chunk(BatchSize))
        {
            var rows = await db.BankQuestionVersions.AsNoTracking().Where(v => batch.Contains(v.Id)).ToListAsync(cancellationToken);
            rows.ForEach(v => versions[v.Id] = v);
        }

        return pools.Select(p => new DrawPool(p.Rule.Id, p.Candidates
                .Select(c => new DrawPoolItem(versions[c.VersionId].ToContent(), BankMapper.RefOf(versions[c.VersionId])))
                .ToList()))
            .ToList();
    }

    /// <summary>Every bank question a rule may draw must have real alternative text for its image (spec §14 #13).</summary>
    public static List<FieldError> AltTextProblems(IReadOnlyList<RulePool> pools, IReadOnlyList<DrawPool> loaded)
    {
        ArgumentNullException.ThrowIfNull(pools);
        ArgumentNullException.ThrowIfNull(loaded);
        return pools.Where(p => loaded.Single(l => l.RuleId == p.Rule.Id).Items
                .Any(i => !QuestionImageRules.HasUsableAltText(i.Content.ImageFileId, i.Content.ImageAltText)))
            .Select(p => new FieldError($"drawRules[{p.Index}]", QuestionImageRules.AltTextRequiredCode))
            .ToList();
    }

    /// <summary>Rules without points per question need a pool whose questions all have the same points.</summary>
    public static List<FieldError> PointProblems(IReadOnlyList<RulePool> pools, IReadOnlyList<DrawPool> loaded)
    {
        ArgumentNullException.ThrowIfNull(pools);
        ArgumentNullException.ThrowIfNull(loaded);
        return pools.Where(p => p.Rule.PointsEach is null)
            .Where(p => loaded.Single(l => l.RuleId == p.Rule.Id).Items.Select(i => i.Content.Points).Distinct().Count() > 1)
            .Select(p => new FieldError($"drawRules[{p.Index}]", "DRAW_POINTS_DIFFER"))
            .ToList();
    }

    private static Dictionary<string, int> Numbers(int available, int required) =>
        new Dictionary<string, int>(StringComparer.Ordinal) { ["available"] = available, ["required"] = required };

    /// <summary>The first combination of rules whose union of pools is smaller than their total count (≤ 2^10 subsets).</summary>
    private static (int Available, int Required)? OverlapShortfall(IReadOnlyList<RulePool> pools)
    {
        for (var mask = 1; mask < 1 << pools.Count; mask++)
        {
            var union = new HashSet<Guid>();
            var required = 0;
            for (var i = 0; i < pools.Count; i++)
            {
                if ((mask & (1 << i)) == 0)
                {
                    continue;
                }

                required += pools[i].Rule.Count;
                union.UnionWith(pools[i].Candidates.Select(c => c.BankQuestionId));
            }

            if (union.Count < required)
            {
                return (union.Count, required);
            }
        }

        return null;
    }

    private async Task<RulePool> CandidatesAsync(TestDrawRule rule, int index, HashSet<Guid> fixedBankIds,
        CancellationToken cancellationToken)
    {
        var root = await access.ReadableCategories().AsNoTracking().SingleOrDefaultAsync(c => c.Id == rule.CategoryId, cancellationToken);
        if (root is null)
        {
            return new RulePool(rule, index, CategoryFound: false, [], Truncated: false);
        }

        var categories = access.Subtree(root, rule.IncludeSubcategories);
        var questions = access.ReadableQuestions().Where(q => !q.IsArchived && categories.Any(c => c.Id == q.CategoryId));
        if (rule.Difficulty is { } difficulty)
        {
            questions = questions.Where(q => q.Difficulty == difficulty);
        }

        foreach (var tag in rule.Tags)
        {
            questions = questions.Where(q => q.Tags.Any(t => t.Value == tag));
        }

        var rows = await questions.OrderBy(q => q.Id)
            .Select(q => new PoolCandidate(q.Id, q.CurrentVersionId, q.CurrentVersionNo, q.Difficulty))
            .Take(DomainLimits.MaxDrawPoolSize + fixedBankIds.Count + 1)
            .ToListAsync(cancellationToken);
        var candidates = rows.Where(c => !fixedBankIds.Contains(c.BankQuestionId)).ToList();
        return candidates.Count > DomainLimits.MaxDrawPoolSize
            ? new RulePool(rule, index, CategoryFound: true, candidates[..DomainLimits.MaxDrawPoolSize], Truncated: true)
            : new RulePool(rule, index, CategoryFound: true, candidates, Truncated: false);
    }
}
