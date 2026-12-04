using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Bank;

/// <summary>
/// The candidates of one draw rule, without the bank questions the test already contains as fixed questions.
/// <see cref="CategoryFound"/> is false when the category was deleted or is no longer shared with the teacher.
/// </summary>
internal sealed record RulePool(TestDrawRule Rule, int Index, bool CategoryFound, IReadOnlyList<PoolCandidate> Candidates, bool Truncated);
