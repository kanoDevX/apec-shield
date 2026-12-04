using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Assigns a distinct bank question to every draw slot (bipartite matching, Kuhn's augmenting paths after a
/// greedy pass). Candidates are pool questions; two candidates with the same bank question id conflict.
/// </summary>
internal sealed class SlotMatching(IReadOnlyList<Question[]> slots)
{
    private readonly Dictionary<Guid, int> _slotOfBank = [];
    private readonly Question?[] _assigned = new Question?[slots.Count];

    /// <summary>One question per slot in slot order, or <c>null</c> when no assignment exists.</summary>
    public List<Question>? Solve()
    {
        for (var slot = 0; slot < slots.Count; slot++)
        {
            if (!Greedy(slot) && !Augment(slot, []))
            {
                return null;
            }
        }

        return _assigned.Select(q => q!).ToList();
    }

    private bool Greedy(int slot)
    {
        var candidate = Array.Find(slots[slot], c => !_slotOfBank.ContainsKey(c.BankQuestionId!.Value));
        if (candidate is null)
        {
            return false;
        }

        _slotOfBank[candidate.BankQuestionId!.Value] = slot;
        _assigned[slot] = candidate;
        return true;
    }

    private bool Augment(int slot, HashSet<Guid> visited)
    {
        foreach (var candidate in slots[slot].Where(c => visited.Add(c.BankQuestionId!.Value)))
        {
            var bankId = candidate.BankQuestionId!.Value;
            if (!_slotOfBank.TryGetValue(bankId, out var holder) || Augment(holder, visited))
            {
                _slotOfBank[bankId] = slot;
                _assigned[slot] = candidate;
                return true;
            }
        }

        return false;
    }
}
