using System.Text.Json.Serialization;

namespace ApecShield.Application.Common.Results;

/// <summary>A validation problem attached to a single input field.</summary>
/// <param name="Field">camelCase path of the field, e.g. <c>options[2].text</c>.</param>
/// <param name="Code">Stable code, e.g. <c>REQUIRED</c>, <c>TOO_LONG</c>.</param>
/// <param name="Values">Optional numbers for the message, e.g. <c>{ available: 7, required: 10 }</c>.</param>
public sealed record FieldError(
    string Field,
    string Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, int>? Values = null);
