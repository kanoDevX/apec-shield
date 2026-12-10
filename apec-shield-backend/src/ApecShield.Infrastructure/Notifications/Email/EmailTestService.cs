using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Settings;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Notifications.Email;

/// <inheritdoc cref="IEmailTestService"/>
internal sealed partial class EmailTestService(
    IEmailSender sender,
    ApecShieldDbContext db,
    ICurrentUser currentUser,
    IAuditLogger audit,
    TimeProvider time,
    ILogger<EmailTestService> logger) : IEmailTestService
{
    public async Task<Result<EmailTestResult>> SendTestAsync(CancellationToken cancellationToken)
    {
        if (!sender.IsConfigured)
        {
            return Error.Conflict(IEmailTestService.NotConfiguredCode);
        }

        var userId = currentUser.UserId ?? throw new InvalidOperationException("An authenticated admin is required.");
        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(email))
        {
            return Error.Conflict(IEmailTestService.NoAddressCode);
        }

        var now = time.GetUtcNow();
        var message = new EmailMessage(
            email,
            "APEC Shield: test e-mail",
            $"This is a test message from APEC Shield, sent at {now:u}. If you can read it, e-mail delivery works.",
            $"<p>This is a test message from APEC Shield, sent at {now:u}.</p><p>If you can read it, e-mail delivery works.</p>");
        try
        {
            await sender.SendAsync(message, cancellationToken);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogSendFailed(logger, error.GetType().Name);
            await audit.WriteAsync(AuditActions.EmailTestFailed, "Settings", "email", new { error = error.GetType().Name },
                cancellationToken: cancellationToken);
            return Error.Conflict(IEmailTestService.SendFailedCode, error.GetType().Name);
        }

        await audit.WriteAsync(AuditActions.EmailTestSent, "Settings", "email", cancellationToken: cancellationToken);
        return new EmailTestResult(Mask(email), now);
    }

    /// <summary><c>alice@example.com</c> → <c>a***@example.com</c>.</summary>
    internal static string Mask(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? "***" : $"{email[0]}***{email[at..]}";
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Test e-mail failed: {ErrorType}")]
    private static partial void LogSendFailed(ILogger logger, string errorType);
}
