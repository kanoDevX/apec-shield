using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Notifications;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>The caller's notification centre. Row-level security limits every query to the caller's own rows as well.</summary>
internal sealed class NotificationService(ApecShieldDbContext db, INotificationRealtime realtime, TimeProvider time) : INotificationService
{
    public const string NotFoundCode = "NOTIFICATION_NOT_FOUND";

    public async Task<NotificationPageDto> ListAsync(Guid userId, PageRequest page, bool unreadOnly, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var mine = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var filtered = unreadOnly ? mine.Where(n => n.ReadAt == null) : mine;
        var total = await filtered.CountAsync(cancellationToken);
        var rows = await filtered.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip(page.Skip).Take(page.SafePageSize).ToListAsync(cancellationToken);
        var unread = unreadOnly ? total : await mine.CountAsync(n => n.ReadAt == null, cancellationToken);
        return new NotificationPageDto(rows.Select(ToDto).ToList(), page.SafePage, page.SafePageSize, total, unread);
    }

    public async Task<Result> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, cancellationToken);
        if (notification is null)
        {
            return Error.NotFound(NotFoundCode);
        }

        notification.MarkRead(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await realtime.UnreadChangedAsync(userId, await UnreadAsync(userId, cancellationToken), cancellationToken);
        return Result.Success();
    }

    public async Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var changed = await db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);
        await realtime.UnreadChangedAsync(userId, 0, cancellationToken);
        return changed;
    }

    public async Task<IReadOnlyList<NotificationPreferenceDto>> PreferencesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var stored = await db.NotificationPreferences.AsNoTracking().Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => (p.EventType, p.Channel), p => p.Enabled, cancellationToken);
        return NotificationTypes.All.Select(type => new NotificationPreferenceDto(type,
                stored.GetValueOrDefault((type, NotificationChannel.InApp), NotificationTypes.DefaultInApp(type)),
                stored.GetValueOrDefault((type, NotificationChannel.Email), false)))
            .ToList();
    }

    public async Task<IReadOnlyList<NotificationPreferenceDto>> SetPreferencesAsync(Guid userId,
        UpdateNotificationPreferencesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stored = await db.NotificationPreferences.Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => (p.EventType, p.Channel), cancellationToken);
        foreach (var preference in request.Preferences)
        {
            Set(stored, userId, preference.EventType, NotificationChannel.InApp, preference.InApp);
            Set(stored, userId, preference.EventType, NotificationChannel.Email, preference.Email);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await PreferencesAsync(userId, cancellationToken);
    }

    private void Set(Dictionary<(string, NotificationChannel), NotificationPreference> stored, Guid userId, string type,
        NotificationChannel channel, bool enabled)
    {
        if (stored.TryGetValue((type, channel), out var existing))
        {
            existing.Set(enabled);
        }
        else
        {
            db.NotificationPreferences.Add(NotificationPreference.Create(userId, type, channel, enabled));
        }
    }

    private Task<int> UnreadAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, cancellationToken);

    private static NotificationDto ToDto(Notification n) =>
        new(n.Id, n.Type, OutboxEnvelope.ParsePayload(n.PayloadJson), n.CreatedAt, n.ReadAt);
}
