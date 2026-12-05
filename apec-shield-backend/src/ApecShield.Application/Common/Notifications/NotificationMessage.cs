namespace ApecShield.Application.Common.Notifications;

/// <summary>
/// A notification for <see cref="UserIds"/>, or for the audience the dispatcher resolves from the payload
/// (<see cref="NotificationAudience"/>). <see cref="Payload"/> contains identifiers only, never scores or names.
/// </summary>
public sealed record NotificationMessage(string Type, IReadOnlyList<Guid> UserIds, IReadOnlyDictionary<string, string> Payload,
    NotificationAudience Audience = NotificationAudience.Users);
