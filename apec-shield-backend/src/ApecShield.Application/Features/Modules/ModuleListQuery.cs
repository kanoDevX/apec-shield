using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Modules;

public sealed record ModuleListQuery(
    bool? IncludeArchived = null,
    Guid? SemesterId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize);
