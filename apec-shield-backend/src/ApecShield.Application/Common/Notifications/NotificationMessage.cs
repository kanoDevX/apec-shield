namespace ApecShield.Application.Common.Notifications;

/// <summary>A notification for one or more users. <see cref="Payload"/> contains identifiers only, never scores or names.</summary>
public sealed record NotificationMessage(string Type, IReadOnlyList<Guid> UserIds, IReadOnlyDictionary<string, string> Payload);
