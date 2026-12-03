using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Admin.Audit;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

internal sealed class AuditLogQueryService(ApecShieldDbContext db) : IAuditLogQueryService
{
    public async Task<PagedResult<AuditLogEntryDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var paging = new PageRequest(query.Page, query.PageSize);
        var logs = db.AuditLogs.AsNoTracking();
        if (query.ActorId is { } actor)
        {
            logs = logs.Where(a => a.ActorId == actor);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logs = logs.Where(a => a.Action == query.Action);
        }

        if (query.From is { } from)
        {
            logs = logs.Where(a => a.At >= from);
        }

        if (query.To is { } to)
        {
            logs = logs.Where(a => a.At < to);
        }

        var total = await logs.CountAsync(cancellationToken);
        var items = await (from a in logs
                           join u in db.Users on a.ActorId equals u.Id into actors
                           from u in actors.DefaultIfEmpty()
                           orderby a.Id descending
                           select new AuditLogEntryDto(a.Id, a.ActorId, u == null ? null : u.UserName, a.Action, a.EntityType,
                               a.EntityId, a.At, a.DetailsJson))
            .Skip(paging.Skip).Take(paging.SafePageSize).ToListAsync(cancellationToken);
        return new PagedResult<AuditLogEntryDto>(items, paging.SafePage, paging.SafePageSize, total);
    }
}
