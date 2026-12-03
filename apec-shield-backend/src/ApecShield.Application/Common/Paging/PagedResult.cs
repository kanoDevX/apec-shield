namespace ApecShield.Application.Common.Paging;

/// <summary>Standard paged response shape: <c>{ items, page, pageSize, totalCount }</c>.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
