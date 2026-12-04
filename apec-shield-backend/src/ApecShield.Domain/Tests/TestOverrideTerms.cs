namespace ApecShield.Domain.Tests;

/// <summary>The changeable part of a <see cref="TestOverride"/>; <c>null</c> keeps the test's (or the group's) value.</summary>
public sealed record TestOverrideTerms(
    string Reason,
    DateTimeOffset? AvailableFrom = null,
    DateTimeOffset? AvailableUntil = null,
    int? DurationMinutes = null,
    int? ExtraAttempts = null);
