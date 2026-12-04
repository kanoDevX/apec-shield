namespace ApecShield.Application.Features.Bank;

public sealed record BankVersionSummaryDto(Guid Id, int VersionNo, Guid CreatedByUserId, DateTimeOffset CreatedAt, bool IsCurrent);
