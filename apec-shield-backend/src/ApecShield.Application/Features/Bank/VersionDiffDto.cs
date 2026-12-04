namespace ApecShield.Application.Features.Bank;

/// <summary>Field-level difference from <see cref="FromVersion"/> to <see cref="ToVersion"/>.</summary>
public sealed record VersionDiffDto(int FromVersion, int ToVersion, IReadOnlyList<FieldChangeDto> Changes);
