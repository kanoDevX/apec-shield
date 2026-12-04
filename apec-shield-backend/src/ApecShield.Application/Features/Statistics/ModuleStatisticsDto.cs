namespace ApecShield.Application.Features.Statistics;

/// <summary>Module summary across its tests; <c>Overall</c> pools all latest finished attempts.</summary>
public sealed record ModuleStatisticsDto(
    Guid ModuleId,
    string SubjectName,
    string Code,
    int Students,
    ScoreSummaryDto Overall,
    IReadOnlyList<ModuleTestStatisticsDto> Tests);
