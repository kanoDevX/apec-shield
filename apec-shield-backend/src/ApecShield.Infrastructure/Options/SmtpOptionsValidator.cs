using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Options;

/// <summary>The sender address must be valid when set; plain-text SMTP is allowed only to a relay on the local host.</summary>
internal sealed class SmtpOptionsValidator : IValidateOptions<SmtpOptions>
{
    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!string.IsNullOrWhiteSpace(options.FromAddress) && !System.Net.Mail.MailAddress.TryCreate(options.FromAddress, out _))
        {
            return ValidateOptionsResult.Fail("Smtp:FromAddress is not a valid e-mail address.");
        }

        return options.Security == SmtpSecurity.None && options.IsConfigured
            && options.Host is not ("localhost" or "127.0.0.1" or "::1")
            ? ValidateOptionsResult.Fail("Smtp:Security=None is only allowed for a relay on localhost.")
            : ValidateOptionsResult.Success;
    }
}
