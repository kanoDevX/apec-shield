namespace ApecShield.Application.Features.Statistics;

/// <summary>Attempts whose percent falls in [<c>FromPercent</c>, <c>ToPercent</c>) — the last bucket includes 100.</summary>
public sealed record HistogramBucketDto(int FromPercent, int ToPercent, int Count);
