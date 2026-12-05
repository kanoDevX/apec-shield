namespace ApecShield.Application.Features.Gradebook;

/// <summary>
/// One student's line. <see cref="WeightedPercent"/> is computed from the items; <see cref="Final"/> uses the manual
/// adjustment when there is one (<see cref="IsAdjusted"/>).
/// </summary>
public sealed record GradebookRowDto(
    Guid StudentId,
    string FullName,
    string UserName,
    string? GroupName,
    IReadOnlyList<GradebookCellDto> Cells,
    decimal WeightedPercent,
    bool IsAdjusted,
    decimal? AdjustedPercent,
    string? AdjustmentComment,
    GradeSummaryDto Final);
