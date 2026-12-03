namespace ApecShield.Application.Common.Results;

/// <summary>A validation problem attached to a single input field.</summary>
/// <param name="Field">camelCase path of the field, e.g. <c>options[2].text</c>.</param>
/// <param name="Code">Stable code, e.g. <c>REQUIRED</c>, <c>TOO_LONG</c>.</param>
public sealed record FieldError(string Field, string Code);
