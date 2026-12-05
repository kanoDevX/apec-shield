using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Notifications;

/// <summary>The caller's own notification centre (<c>/me/notifications</c>) and preferences.</summary>
public interface INotificationService
{
    Task<NotificationPageDto> ListAsync(Guid userId, PageRequest page, bool unreadOnly, CancellationToken cancellationToken);

    Task<Result> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken);

    Task<int> MarkAllReadAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<NotificationPreferenceDto>> PreferencesAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<NotificationPreferenceDto>> SetPreferencesAsync(Guid userId, UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken);
}
