using ApecShield.Application.Features.Results;

namespace ApecShield.Infrastructure.Results;

/// <summary>All result rows of a test, unfiltered, plus every attempt (voided included).</summary>
internal sealed record TestResultsSource(
    Guid TestId,
    string Title,
    decimal PassingPercent,
    int Assigned,
    IReadOnlyList<TestResultRowDto> Rows,
    IReadOnlyList<AttemptFacts> Attempts);
