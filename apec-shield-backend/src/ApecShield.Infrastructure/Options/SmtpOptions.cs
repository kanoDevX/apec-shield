using System.ComponentModel.DataAnnotations;

namespace ApecShield.Infrastructure.Options;

/// <summary>
/// Outgoing mail (F16). Section <c>Smtp</c>; e-mail stays off while <see cref="Host"/> is empty. The password comes from
/// user secrets or the environment (<c>Smtp__Password</c>), never from a committed file.
/// </summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Sender address; checked by <see cref="SmtpOptionsValidator"/> when set.</summary>
    public string? FromAddress { get; set; }

    [StringLength(200)]
    public string FromName { get; set; } = "APEC Shield";

    [Range(1, 120)]
    public int TimeoutSeconds { get; set; } = 30;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}
