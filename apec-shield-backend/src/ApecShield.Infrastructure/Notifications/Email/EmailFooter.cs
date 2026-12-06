namespace ApecShield.Infrastructure.Notifications.Email;

/// <summary>
/// What every e-mail ends with (spec §14 #16, #18): the college's business details, the "manage notifications" link and —
/// for non-essential e-mails — the one-click unsubscribe link.
/// </summary>
internal sealed record EmailFooter(string BusinessDetails, string ManageUrl, string? UnsubscribeUrl, string? UnsubscribeMailto);
