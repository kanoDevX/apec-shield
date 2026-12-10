using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Settings;

/// <summary>Sends a test e-mail to the calling admin, to check the SMTP configuration (<c>/admin/settings/email/test</c>).</summary>
public interface IEmailTestService
{
    const string NotConfiguredCode = "EMAIL_NOT_CONFIGURED";
    const string NoAddressCode = "EMAIL_NO_ADDRESS";
    const string SendFailedCode = "EMAIL_SEND_FAILED";

    Task<Result<EmailTestResult>> SendTestAsync(CancellationToken cancellationToken);
}
