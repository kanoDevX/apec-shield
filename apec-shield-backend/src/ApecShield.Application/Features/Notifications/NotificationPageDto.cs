namespace ApecShield.Application.Features.Notifications;

/// <summary>A page of the caller's notifications and the unread counter.</summary>
public sealed record NotificationPageDto(IReadOnlyList<NotificationDto> Items, int Page, int PageSize, int TotalCount, int Unread);
