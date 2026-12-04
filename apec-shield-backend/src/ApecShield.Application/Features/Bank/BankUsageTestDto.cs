namespace ApecShield.Application.Features.Bank;

/// <summary>A test that contains the question as a fixed question or in a frozen draw pool.</summary>
public sealed record BankUsageTestDto(Guid TestId, string Title, int? VersionNo, bool InDrawPool);
