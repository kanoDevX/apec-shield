namespace ApecShield.Application.Features.Bank;

/// <summary>
/// Where a bank question is used and how it performed, across the caller's tests: times served and the
/// p-value (share of graded answers that were fully correct), in total and per version.
/// </summary>
public sealed record BankUsageDto(
    IReadOnlyList<BankUsageTestDto> Tests,
    int TimesServed,
    decimal? PValue,
    IReadOnlyList<BankVersionUsageDto> Versions);
