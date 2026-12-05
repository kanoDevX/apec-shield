namespace ApecShield.Infrastructure.Notifications.Email;

/// <summary>Sends one e-mail. Replaced by a fake in tests.</summary>
public interface IEmailSender
{
    bool IsConfigured { get; }

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
