using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>Outcome of a submit. Scores are present only when the test's result visibility allows it.</summary>
public sealed record SubmitResultDto(
    Guid AttemptId,
    AttemptStatus Status,
    DateTimeOffset SubmittedAt,
    ResultVisibility ResultVisibility,
    bool GradingPending,
    decimal? Score,
    decimal? MaxScore,
    decimal? Percent);
