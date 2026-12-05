namespace ApecShield.Infrastructure.Options;

public enum SmtpSecurity
{
    /// <summary>STARTTLS required (port 587).</summary>
    StartTls = 0,

    /// <summary>Implicit TLS (port 465).</summary>
    SslOnConnect = 1,

    /// <summary>No TLS: only for a relay on the same host (validated).</summary>
    None = 2,
}
