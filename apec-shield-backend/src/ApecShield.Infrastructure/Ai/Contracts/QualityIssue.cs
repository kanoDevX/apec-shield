namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One issue reported by the quality review; <see cref="QuestionRef"/> is <c>null</c> for test-wide issues.</summary>
internal sealed record QualityIssue(string Code, string Severity, string Message, string? QuestionRef = null, string? Suggestion = null);
