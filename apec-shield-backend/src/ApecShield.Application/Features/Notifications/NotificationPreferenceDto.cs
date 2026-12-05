namespace ApecShield.Application.Features.Notifications;

public sealed record NotificationPreferenceDto(string EventType, bool InApp, bool Email);
