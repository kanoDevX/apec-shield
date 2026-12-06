using System.Security.Cryptography;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.Infrastructure.Compliance;

/// <inheritdoc cref="IDataRequestService"/>
internal sealed class DataRequestService(
    ApecShieldDbContext db,
    ICurrentUser currentUser,
    IAuditLogger audit,
    INotificationPublisher notifications,
    IServiceScopeFactory scopes,
    ISystemSettings settings,
    TimeProvider time) : IDataRequestService
{
    private const string Entity = "DataRequest";
    private static readonly TimeSpan SelfServiceInterval = TimeSpan.FromDays(1);

    public async Task<Result<DataRequestDto>> CreateAsync(Guid userId, CreateDataRequestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.AnonymisedAt == null, cancellationToken))
        {
            return Error.NotFound("USER_NOT_FOUND");
        }

        if (await db.DataRequests.AnyAsync(r => r.UserId == userId && r.Kind == request.Kind && r.Status == DataRequestStatus.Pending,
                cancellationToken))
        {
            return Error.Conflict(ComplianceErrors.RequestAlreadyOpen);
        }

        var now = time.GetUtcNow();
        var by = currentUser.UserId ?? userId;
        var since = now - SelfServiceInterval;
        if (by == userId && await db.DataRequests.AnyAsync(r => r.UserId == userId && r.RequestedBy == userId && r.RequestedAt > since,
                cancellationToken))
        {
            return Error.TooManyRequests(ComplianceErrors.RequestRateLimited); // self-service: one request a day
        }

        var dueDays = await settings.GetIntAsync(SettingKeys.DataRequestDueWorkingDays, cancellationToken) ?? 10;
        var created = DataRequest.Create(userId, request.Kind, by, now, DataRequestTexts.AddWorkingDays(now, dueDays),
            string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());
        db.DataRequests.Add(created);
        audit.Add(AuditActions.DataRequestCreated, Entity, created.Id.ToString(), new { kind = request.Kind.ToString(), userId });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(created, await LanguageOfAsync(userId, cancellationToken));
    }

    public async Task<IReadOnlyList<DataRequestDto>> MineAsync(Guid userId, CancellationToken cancellationToken)
    {
        var language = await LanguageOfAsync(userId, cancellationToken);
        return (await db.DataRequests.AsNoTracking().Where(r => r.UserId == userId).OrderByDescending(r => r.RequestedAt)
            .ToListAsync(cancellationToken)).Select(r => ToDto(r, language)).ToList();
    }

    public async Task<PagedResult<DataRequestDto>> ListAsync(DataRequestStatus? status, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var query = db.DataRequests.AsNoTracking();
        if (status is { } wanted)
        {
            query = query.Where(r => r.Status == wanted);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(r => r.Status).ThenBy(r => r.RequestedAt).Skip(page.Skip).Take(page.SafePageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<DataRequestDto>(rows.Select(r => ToDto(r)).ToList(), page.SafePage, page.SafePageSize, total);
    }

    public async Task<Result<DataRequestProcessedDto>> ProcessAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var request = await db.DataRequests.SingleOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (request is null)
        {
            return Error.NotFound(ComplianceErrors.RequestNotFound);
        }

        if (request.Status != DataRequestStatus.Pending)
        {
            return Error.Conflict(ComplianceErrors.RequestNotPending);
        }

        var admin = currentUser.UserId ?? Guid.Empty;
        string? token = null;
        if (request.Kind == DataRequestKind.Export)
        {
            token = await ExportAsync(request, admin, cancellationToken);
        }
        else
        {
            var subjectIsAdmin = await db.UserRoles.Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .AnyAsync(x => x.UserId == request.UserId && x.Name == Roles.Admin, cancellationToken);
            if (subjectIsAdmin)
            {
                return Error.Conflict(ComplianceErrors.EraseAdmin);
            }

            var outcome = await InSystemScopeAsync((sp, ct) => sp.GetRequiredService<AccountEraser>().EraseAsync(request.UserId, ct),
                cancellationToken);
            request.CompleteErasure(outcome.Restricted,
                outcome.Restricted ? $"Anonymised. Kept (records the college must keep): {string.Join(", ", outcome.Kept)}" : null, admin,
                time.GetUtcNow());
        }

        audit.Add(AuditActions.DataRequestProcessed, Entity, request.Id.ToString(),
            new { kind = request.Kind.ToString(), status = request.Status.ToString(), request.UserId });
        notifications.Publish(new NotificationMessage(NotificationTypes.DataRequestCompleted, [request.UserId],
            NotificationPayload.Of(("requestId", request.Id), ("kind", request.Kind), ("status", request.Status))));
        await db.SaveChangesAsync(cancellationToken);
        return new DataRequestProcessedDto(ToDto(request, await LanguageOfAsync(request.UserId, cancellationToken)), token);
    }

    public async Task<Result<DataRequestDto>> RejectAsync(Guid requestId, RejectDataRequestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await db.DataRequests.SingleOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (row is null)
        {
            return Error.NotFound(ComplianceErrors.RequestNotFound);
        }

        if (row.Status != DataRequestStatus.Pending)
        {
            return Error.Conflict(ComplianceErrors.RequestNotPending);
        }

        row.Reject(request.Reason.Trim(), currentUser.UserId ?? Guid.Empty, time.GetUtcNow());
        audit.Add(AuditActions.DataRequestRejected, Entity, row.Id.ToString(), new { kind = row.Kind.ToString(), row.UserId });
        notifications.Publish(new NotificationMessage(NotificationTypes.DataRequestCompleted, [row.UserId],
            NotificationPayload.Of(("requestId", row.Id), ("kind", row.Kind), ("status", row.Status))));
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(row, await LanguageOfAsync(row.UserId, cancellationToken));
    }

    public async Task<Result<DataExportFile>> DownloadAsync(string token, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        var request = await db.DataRequests.SingleOrDefaultAsync(r => r.DownloadTokenHash == hash, cancellationToken);
        if (request is null || (request.UserId != currentUser.UserId && !string.Equals(currentUser.Role, Roles.Admin, StringComparison.Ordinal)))
        {
            return Error.NotFound(ComplianceErrors.RequestNotFound);
        }

        var content = request.TakeDownload(time.GetUtcNow());
        if (content is null)
        {
            return Error.Conflict(ComplianceErrors.ExportUnavailable);
        }

        audit.Add(AuditActions.DataExportDownloaded, Entity, request.Id.ToString(), new { request.UserId });
        await db.SaveChangesAsync(cancellationToken);
        return new DataExportFile(content, $"apec-shield-data-{request.RequestedAt:yyyyMMdd}.zip");
    }

    private async Task<string> ExportAsync(DataRequest request, Guid admin, CancellationToken cancellationToken)
    {
        var language = await db.Users.Where(u => u.Id == request.UserId).Select(u => u.PreferredLanguage).SingleAsync(cancellationToken);
        var zip = await InSystemScopeAsync((sp, ct) => sp.GetRequiredService<PersonalDataExporter>()
            .BuildAsync(request.UserId, LanguageCodes.FromContentLanguage(language), ct), cancellationToken);
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        request.CompleteExport(zip, Hash(token), admin, time.GetUtcNow());
        return token;
    }

    /// <summary>Export and erasure read and delete rows of another person, which only the System session may do.</summary>
    private async Task<T> InSystemScopeAsync<T>(Func<IServiceProvider, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        return await work(scope.ServiceProvider, cancellationToken);
    }

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private async Task<string> LanguageOfAsync(Guid userId, CancellationToken cancellationToken) =>
        LanguageCodes.FromContentLanguage(await db.Users.Where(u => u.Id == userId).Select(u => u.PreferredLanguage).SingleOrDefaultAsync(cancellationToken));

    /// <summary>The explanation is given in the person's language when it is known (their own list, their request).</summary>
    private DataRequestDto ToDto(DataRequest r, string? language = null) =>
        new(r.Id, r.UserId, r.Kind, r.Status, r.RequestedAt, r.ProcessedAt, r.Note,
            r.ExportContent is not null && r.DownloadExpiresAt > time.GetUtcNow(), r.DownloadExpiresAt, r.DueAt, r.RequestNote,
            language is null ? null : DataRequestTexts.Explain(r, language, DataRequestTexts.KeptFrom(r.Note)));
}
