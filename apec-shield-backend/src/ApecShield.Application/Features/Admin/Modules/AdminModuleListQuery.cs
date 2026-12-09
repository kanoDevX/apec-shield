using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Admin.Modules;

public sealed record AdminModuleListQuery(
    string? Search = null,
    Guid? OwnerTeacherId = null,
    bool? IncludeArchived = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize);
