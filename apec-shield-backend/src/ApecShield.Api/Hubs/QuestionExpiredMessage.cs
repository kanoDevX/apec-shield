namespace ApecShield.Api.Hubs;

/// <summary>The time limit of the question at <c>Position</c> ran out; the client advances to the next question.</summary>
public sealed record QuestionExpiredMessage(Guid AttemptId, int Position);
