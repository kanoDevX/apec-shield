namespace ApecShield.Infrastructure.Compliance;

/// <summary>Result of an erasure: whether the identity had to be kept, and which record categories were kept.</summary>
internal sealed record ErasureOutcome(bool Restricted, IReadOnlyList<string> Kept);
