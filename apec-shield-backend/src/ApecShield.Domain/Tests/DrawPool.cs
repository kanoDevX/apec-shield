namespace ApecShield.Domain.Tests;

/// <summary>The resolved pool of one draw rule, frozen into the test when it is published.</summary>
public sealed record DrawPool(Guid RuleId, IReadOnlyList<DrawPoolItem> Items);
