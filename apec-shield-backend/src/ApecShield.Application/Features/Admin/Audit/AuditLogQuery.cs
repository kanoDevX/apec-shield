using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Admin.Audit;

public sealed record AuditLogQuery(
    Guid? ActorId = null,
    string? Action = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize);
