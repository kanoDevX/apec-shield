using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Results;

/// <summary>Results page of a test: summary counts plus a page of student rows.</summary>
public sealed record TestResultsDto(
    Guid TestId,
    string Title,
    decimal PassingPercent,
    int Assigned,
    int Started,
    int Finished,
    int PendingManual,
    PagedResult<TestResultRowDto> Rows);
