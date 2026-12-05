namespace ApecShield.Application.Features.Appeals;

/// <summary>
/// The question was wrong: every finished attempt that contains it gets full points for it, open appeals on it are
/// accepted, and the attempts are regraded.
/// </summary>
public sealed record AcceptForAllRequest(Guid QuestionId, string? Reply);
