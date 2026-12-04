using System.Text.Json;
using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Calculated;

/// <summary>The values one attempt got for a calculated question and the expected answer computed from them.</summary>
public sealed record CalculatedVariant(IReadOnlyDictionary<string, decimal> Values, double Expected)
{
    /// <summary>The stored form of <see cref="Values"/> (<c>AttemptQuestion.VariablesJson</c>).</summary>
    public string ValuesJson() => JsonSerializer.Serialize(Values, DomainJson.Options);

    public static IReadOnlyDictionary<string, decimal> ParseValues(string? json) =>
        string.IsNullOrEmpty(json)
            ? new Dictionary<string, decimal>(StringComparer.Ordinal)
            : new Dictionary<string, decimal>(
                JsonSerializer.Deserialize<Dictionary<string, decimal>>(json, DomainJson.Options) ?? [], StringComparer.Ordinal);
}
