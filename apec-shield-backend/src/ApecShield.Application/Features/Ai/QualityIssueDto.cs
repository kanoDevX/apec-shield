namespace ApecShield.Application.Features.Ai;

/// <summary>One finding of a quality review; <see cref="QuestionId"/> is <c>null</c> for test-wide issues.</summary>
public sealed record QualityIssueDto(Guid? QuestionId, string Code, string Severity, string Message, string? Suggestion);
