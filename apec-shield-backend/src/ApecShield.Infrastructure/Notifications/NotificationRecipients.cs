using ApecShield.Application.Common.Notifications;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>
/// Resolves who receives a message (audience, active accounts only) and applies each user's preferences. Runs in the
/// dispatcher's System session.
/// </summary>
internal sealed class NotificationRecipients(ApecShieldDbContext db)
{
    public async Task<IReadOnlyList<NotificationRecipient>> ResolveAsync(string type, OutboxEnvelope envelope, CancellationToken cancellationToken)
    {
        var ids = await AudienceAsync(envelope, cancellationToken);
        if (ids.Count == 0)
        {
            return [];
        }

        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id) && u.IsActive && u.AnonymisedAt == null)
            .Select(u => new { u.Id, u.Email, u.PreferredLanguage }).ToListAsync(cancellationToken);
        var preferences = await db.NotificationPreferences.AsNoTracking()
            .Where(p => ids.Contains(p.UserId) && p.EventType == type)
            .ToDictionaryAsync(p => (p.UserId, p.Channel), p => p.Enabled, cancellationToken);
        return users.Select(u => new NotificationRecipient(u.Id, u.Email, u.PreferredLanguage,
                preferences.GetValueOrDefault((u.Id, NotificationChannel.InApp), NotificationTypes.DefaultInApp(type)),
                preferences.GetValueOrDefault((u.Id, NotificationChannel.Email), false)))
            .ToList();
    }

    private async Task<List<Guid>> AudienceAsync(OutboxEnvelope envelope, CancellationToken cancellationToken)
    {
        switch (envelope.Audience)
        {
            case NotificationAudience.TeachersOfTest when Id(envelope, "testId") is { } testId:
                var moduleId = await db.Tests.IgnoreQueryFilters().Where(t => t.Id == testId).Select(t => (Guid?)t.ModuleId)
                    .SingleOrDefaultAsync(cancellationToken);
                if (moduleId is null)
                {
                    return [];
                }

                var owner = await db.Modules.IgnoreQueryFilters().Where(m => m.Id == moduleId).Select(m => m.OwnerTeacherId)
                    .ToListAsync(cancellationToken);
                var collaborators = await db.ModuleCollaborators.Where(c => c.ModuleId == moduleId).Select(c => c.TeacherId)
                    .ToListAsync(cancellationToken);
                return [.. owner.Concat(collaborators).Distinct()];
            case NotificationAudience.StudentsOfModule when Id(envelope, "moduleId") is { } module:
                return await db.ModuleStudents.Where(s => s.ModuleId == module).Select(s => s.StudentId).ToListAsync(cancellationToken);
            case NotificationAudience.Users:
                return [.. envelope.UserIds.Distinct()];
            default:
                return [];
        }
    }

    private static Guid? Id(OutboxEnvelope envelope, string key) =>
        envelope.Payload.TryGetValue(key, out var value) && Guid.TryParse(value, out var id) ? id : null;
}
