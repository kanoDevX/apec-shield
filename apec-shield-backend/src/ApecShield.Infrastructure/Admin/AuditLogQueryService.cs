using System.Globalization;
using System.Text;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Export;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Admin.Audit;
using ApecShield.Domain.Security;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

internal sealed class AuditLogQueryService(ApecShieldDbContext db, TimeProvider time) : IAuditLogQueryService
{
    private const string Eol = "\r\n";

    public async Task<PagedResult<AuditLogEntryDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var paging = new PageRequest(query.Page, query.PageSize);
        var logs = Filter(query);
        var total = await logs.CountAsync(cancellationToken);
        var items = await Rows(logs).Skip(paging.Skip).Take(paging.SafePageSize).ToListAsync(cancellationToken);
        return new PagedResult<AuditLogEntryDto>(items, paging.SafePage, paging.SafePageSize, total);
    }

    public async Task<FileDownload> ExportCsvAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var items = await Rows(Filter(query)).Take(IAuditLogQueryService.MaxExportRows).ToListAsync(cancellationToken);
        var csv = new StringBuilder();
        csv.Append("time_utc,actor,action,entity_type,entity_id,details" + Eol);
        foreach (var e in items)
        {
            string[] fields =
            [
                e.At.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), e.ActorUserName ?? string.Empty,
                e.Action, e.EntityType, e.EntityId ?? string.Empty, e.DetailsJson ?? string.Empty,
            ];
            csv.AppendJoin(',', fields.Select(SpreadsheetText.CsvField)).Append(Eol);
        }

        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        var name = $"audit-log-{time.GetUtcNow():yyyy-MM-dd}.csv";
        return new FileDownload(new MemoryStream(bytes), "text/csv; charset=utf-8", name);
    }

    private IQueryable<AuditLogEntryDto> Rows(IQueryable<AuditLog> logs) =>
        from a in logs
        join u in db.Users on a.ActorId equals u.Id into actors
        from u in actors.DefaultIfEmpty()
        orderby a.Id descending
        select new AuditLogEntryDto(a.Id, a.ActorId, u == null ? null : u.UserName, a.Action, a.EntityType,
            a.EntityId, a.At, a.DetailsJson);

    private IQueryable<AuditLog> Filter(AuditLogQuery query)
    {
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

        return logs;
    }
}
