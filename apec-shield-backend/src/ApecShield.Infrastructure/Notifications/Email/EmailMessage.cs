namespace ApecShield.Infrastructure.Notifications.Email;

/// <summary>An e-mail. <see cref="Headers"/> carries extra headers such as <c>List-Unsubscribe</c> (RFC 8058).</summary>
public sealed record EmailMessage(string To, string Subject, string Text, string Html, IReadOnlyDictionary<string, string>? Headers = null);
