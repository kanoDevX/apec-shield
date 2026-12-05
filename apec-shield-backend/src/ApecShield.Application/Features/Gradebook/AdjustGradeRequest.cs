namespace ApecShield.Application.Features.Gradebook;

/// <summary>
/// <c>AdjustedPercent</c>: replaces the student's weighted total; <c>null</c> keeps the computed total and stores the
/// comment only. <c>Remove</c>: deletes the adjustment (no comment needed).
/// </summary>
public sealed record AdjustGradeRequest(decimal? AdjustedPercent, string? Comment, bool Remove = false);
