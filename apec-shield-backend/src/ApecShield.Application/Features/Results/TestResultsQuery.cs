using ApecShield.Application.Common.Paging;
using ApecShield.Domain.Integrity;

namespace ApecShield.Application.Features.Results;

/// <summary>
/// Filters for <c>GET /tests/{id}/attempts</c>. <c>Status</c>: an attempt status name or <c>NotStarted</c>.
/// <c>Sort</c>: <c>name</c> (default), <c>score</c>, <c>startedAt</c>, <c>duration</c>, <c>violations</c> or <c>risk</c>.
/// </summary>
public sealed record TestResultsQuery(
    string? Search = null,
    string? Status = null,
    RiskLevel? Risk = null,
    bool? Flagged = null,
    string? Sort = null,
    bool Descending = false,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize)
{
    public const string NotStarted = "NotStarted";
}
