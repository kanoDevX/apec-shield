using System.Text.Json;
using ApecShield.Application.Features.Ai;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Refs used in one AI request and the ids behind them, stored in <c>AiJob.PseudonymMapJson</c> so results map
/// back to real rows. A ref that is not in the map (or of another kind) is rejected as an invalid result.
/// </summary>
internal sealed class PseudonymMap
{
    private readonly Dictionary<string, Guid> _ids;
    private readonly IPseudonymizer? _pseudonymizer;

    public PseudonymMap(IPseudonymizer pseudonymizer)
    {
        _pseudonymizer = pseudonymizer;
        _ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
    }

    private PseudonymMap(Dictionary<string, Guid> ids)
    {
        _ids = ids;
    }

    public int Count => _ids.Count;

    /// <summary>The ref of <paramref name="id"/>, recorded in the map.</summary>
    public string Add(PseudonymKind kind, Guid id)
    {
        var reference = (_pseudonymizer ?? throw new InvalidOperationException("A parsed map is read-only.")).Ref(kind, id);
        _ids[reference] = id;
        return reference;
    }

    public bool TryResolve(string? reference, PseudonymKind kind, out Guid id)
    {
        id = Guid.Empty;
        return reference is not null
            && reference.StartsWith(HmacPseudonymizer.Prefix(kind), StringComparison.Ordinal)
            && _ids.TryGetValue(reference, out id);
    }

    public string ToJson() => JsonSerializer.Serialize(_ids);

    public static PseudonymMap Parse(string? json) =>
        new(string.IsNullOrEmpty(json)
            ? new Dictionary<string, Guid>(StringComparer.Ordinal)
            : new Dictionary<string, Guid>(
                JsonSerializer.Deserialize<Dictionary<string, Guid>>(json) ?? [], StringComparer.Ordinal));
}
