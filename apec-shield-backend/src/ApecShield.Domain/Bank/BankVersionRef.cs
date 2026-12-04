namespace ApecShield.Domain.Bank;

/// <summary>Points a test question at the immutable bank version it was copied from.</summary>
public sealed record BankVersionRef(Guid BankQuestionId, Guid VersionId, int VersionNo);
