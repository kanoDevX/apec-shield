using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Admin.Users;

public sealed record UserListQuery(
    string? Role = null,
    Guid? GroupId = null,
    bool? IsActive = null,
    string? Search = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize);
