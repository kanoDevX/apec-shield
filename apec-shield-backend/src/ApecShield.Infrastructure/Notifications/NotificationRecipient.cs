using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>An active user a notification goes to, with what the channels need (e-mail may be missing).</summary>
internal sealed record NotificationRecipient(Guid UserId, string? Email, ContentLanguage Language, bool InApp, bool EmailEnabled);
