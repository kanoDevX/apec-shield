using System.Text.Json;

namespace ApecShield.Application.Features.Bank;

/// <summary>One changed field between two versions; values are JSON (<c>null</c> when absent).</summary>
public sealed record FieldChangeDto(string Field, JsonElement? Before, JsonElement? After);
