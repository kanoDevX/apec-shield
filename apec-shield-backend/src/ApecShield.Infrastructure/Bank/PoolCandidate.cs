using ApecShield.Domain.Questions;

namespace ApecShield.Infrastructure.Bank;

/// <summary>A non-archived bank question (current version) matching a draw rule.</summary>
internal sealed record PoolCandidate(Guid BankQuestionId, Guid VersionId, int VersionNo, Difficulty Difficulty);
