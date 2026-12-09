using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Admin.Users;

/// <summary>Admin user list. <c>Sort</c>: name | lastLogin | created, prefix "-" for descending (default name).</summary>
public sealed record UserListQuery(
    string? Role = null,
    Guid? GroupId = null,
    bool? IsActive = null,
    string? Search = null,
    bool? IsLockedOut = null,
    string? Sort = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize);
