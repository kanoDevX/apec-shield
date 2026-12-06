using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Notifications;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.Infrastructure.Notifications.Email;

/// <inheritdoc cref="IEmailUnsubscribeService"/>
internal sealed class EmailUnsubscribeService(UnsubscribeTokens tokens, IServiceScopeFactory scopes, TimeProvider time)
    : IEmailUnsubscribeService
{
    public bool IsValid(string? token) => tokens.Read(token, time.GetUtcNow()) is not null;

    public async Task<Result> UnsubscribeAsync(string? token, CancellationToken cancellationToken)
    {
        if (tokens.Read(token, time.GetUtcNow()) is not { } target)
        {
            return Error.Validation(ComplianceErrors.UnsubscribeInvalid);
        }

        // No signed-in user: the preferences belong to the token's user and are written in a System session.
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        if (!await db.Users.AnyAsync(u => u.Id == target.UserId && u.AnonymisedAt == null, cancellationToken))
        {
            return Result.Success(); // nothing left to unsubscribe
        }

        IReadOnlyList<string> types = [];
        if (string.Equals(target.EventType, UnsubscribeTokens.AllEvents, StringComparison.Ordinal))
        {
            types = NotificationTypes.All;
        }
        else if (NotificationTypes.IsKnown(target.EventType))
        {
            types = [target.EventType];
        }
        var existing = await db.NotificationPreferences
            .Where(p => p.UserId == target.UserId && p.Channel == NotificationChannel.Email).ToListAsync(cancellationToken);
        var changed = 0;
        foreach (var type in types)
        {
            var row = existing.Find(p => string.Equals(p.EventType, type, StringComparison.Ordinal));
            if (row is null)
            {
                db.NotificationPreferences.Add(NotificationPreference.Create(target.UserId, type, NotificationChannel.Email, enabled: false));
                changed++;
            }
            else if (row.Enabled)
            {
                row.Set(false);
                changed++;
            }
        }

        if (changed > 0)
        {
            scope.ServiceProvider.GetRequiredService<IAuditLogger>().Add(AuditActions.EmailUnsubscribed, "User", target.UserId.ToString(),
                new { eventType = target.EventType }, target.UserId);
            await db.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
