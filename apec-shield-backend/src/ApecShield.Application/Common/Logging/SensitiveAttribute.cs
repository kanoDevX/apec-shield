namespace ApecShield.Application.Common.Logging;

/// <summary>
/// Marks a property whose value must never appear in logs (passwords, tokens, codes, answers…).
/// The logging pipeline masks it as <c>***</c> when the containing object is destructured.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class SensitiveAttribute : Attribute;
