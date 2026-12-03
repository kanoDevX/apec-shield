namespace ApecShield.Application.Features.Admin.BulkImport;

/// <summary>Result of a confirmed import. <see cref="SlipToken"/> downloads the credential slip once (10 min).</summary>
public sealed record BulkImportResultDto(int Created, Guid SlipToken, DateTimeOffset SlipExpiresAt);
