using System.Text.Json;
using System.Text.Json.Serialization;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// The attempt's presentation order, stored compactly in <c>AttemptQuestion.OptionOrderJson</c>:
/// indexes into the question's options (by <c>OrderIndex</c>) or into the matching pairs of the key.
/// Questions are frozen once a test has attempts, so the indexes stay valid.
/// </summary>
internal sealed record OptionOrder(
    [property: JsonPropertyName("o")] IReadOnlyList<int>? Options = null,
    [property: JsonPropertyName("l")] IReadOnlyList<int>? Left = null,
    [property: JsonPropertyName("r")] IReadOnlyList<int>? Right = null)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static OptionOrder Empty { get; } = new();

    public string Serialize() => JsonSerializer.Serialize(this, Json);

    public static OptionOrder Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            return JsonSerializer.Deserialize<OptionOrder>(json, Json) ?? Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    /// <summary>Applies <paramref name="order"/> to <paramref name="items"/>; falls back to the natural order when it does not fit.</summary>
    public static IReadOnlyList<T> Apply<T>(IReadOnlyList<T> items, IReadOnlyList<int>? order)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (order is null || order.Count != items.Count || order.Any(i => i < 0 || i >= items.Count)
            || order.Distinct().Count() != order.Count)
        {
            return items;
        }

        return order.Select(i => items[i]).ToList();
    }
}
