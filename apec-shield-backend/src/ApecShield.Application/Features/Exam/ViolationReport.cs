using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Exam;

/// <summary>A violation to apply. <see cref="DetailsJson"/> is already sanitised JSON (≤ 1 KB).</summary>
public sealed record ViolationReport(
    ViolationType Type,
    DateTimeOffset? ClientTimestamp = null,
    int? DurationMs = null,
    string? DetailsJson = null);
