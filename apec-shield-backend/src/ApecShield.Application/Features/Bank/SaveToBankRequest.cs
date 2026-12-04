namespace ApecShield.Application.Features.Bank;

/// <summary>Copies a test question into a bank category as a new bank question (version 1).</summary>
public sealed record SaveToBankRequest(Guid CategoryId, IReadOnlyList<string>? Tags = null);
