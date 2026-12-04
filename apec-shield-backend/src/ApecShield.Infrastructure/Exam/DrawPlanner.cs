using System.Security.Cryptography;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Draws the questions of a test's draw rules for one attempt from the pools frozen at publish, with a
/// cryptographically secure RNG and without replacement: a bank question is served at most once per attempt,
/// across rules and fixed questions. Each rule's slots get shuffled candidate lists; a greedy pass takes the
/// first free candidate (a uniform random subset when pools do not overlap) and augmenting paths
/// (bipartite matching) resolve overlapping pools, so a draw always succeeds when the publish check passed.
/// <para>
/// <c>BalanceDifficulty</c> (rules without a difficulty filter) splits a rule's slots into easy/medium/hard
/// quotas proportional to the pool (largest remainder), so every student gets the same mix. When quotas cannot
/// be met together with other rules, the draw falls back to unbalanced slots.
/// </para>
/// </summary>
internal static class DrawPlanner
{
    public static IReadOnlyList<Question> Draw(Test test, IReadOnlySet<Guid> usedBankIds)
    {
        ArgumentNullException.ThrowIfNull(test);
        ArgumentNullException.ThrowIfNull(usedBankIds);
        if (test.DrawRules.Count == 0)
        {
            return [];
        }

        return TryDraw(test, usedBankIds, balance: true)
            ?? TryDraw(test, usedBankIds, balance: false)
            ?? throw new InvalidOperationException($"Draw rules of test {test.Id} cannot be satisfied.");
    }

    /// <summary>Largest-remainder quotas of <paramref name="count"/> over the difficulty counts of the pool.</summary>
    internal static Dictionary<Difficulty, int> Quotas(IReadOnlyList<Question> pool, int count)
    {
        var groups = pool.GroupBy(q => q.Difficulty).ToDictionary(g => g.Key, g => g.Count());
        var total = pool.Count;
        var quotas = groups.ToDictionary(g => g.Key, g => count * g.Value / total);
        var remainder = count - quotas.Values.Sum();
        foreach (var difficulty in groups.Keys
                     .OrderByDescending(d => (count * groups[d]) % total)
                     .ThenBy(d => d)
                     .Take(remainder))
        {
            quotas[difficulty]++;
        }

        return quotas;
    }

    private static List<Question>? TryDraw(Test test, IReadOnlySet<Guid> usedBankIds, bool balance)
    {
        var slots = new List<Question[]>();
        foreach (var rule in test.DrawRules.OrderBy(r => r.OrderIndex))
        {
            var pool = test.Questions
                .Where(q => q.DrawRuleId == rule.Id && q.BankQuestionId is { } bankId && !usedBankIds.Contains(bankId))
                .ToArray();
            if (balance && rule.BalanceDifficulty && rule.Difficulty is null && pool.Length > 0)
            {
                foreach (var (difficulty, quota) in Quotas(pool, rule.Count))
                {
                    var stratum = pool.Where(q => q.Difficulty == difficulty).ToArray();
                    slots.AddRange(Enumerable.Range(0, quota).Select(_ => Shuffled(stratum)));
                }
            }
            else
            {
                slots.AddRange(Enumerable.Range(0, rule.Count).Select(_ => Shuffled(pool)));
            }
        }

        return new SlotMatching(slots).Solve();
    }

    private static Question[] Shuffled(Question[] pool)
    {
        var copy = pool.ToArray();
        RandomNumberGenerator.Shuffle(copy.AsSpan());
        return copy;
    }
}
