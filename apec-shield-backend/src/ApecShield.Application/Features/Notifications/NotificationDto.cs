namespace ApecShield.Application.Features.Notifications;

public sealed record NotificationDto(Guid Id, string Type, IReadOnlyDictionary<string, string> Payload, DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);
