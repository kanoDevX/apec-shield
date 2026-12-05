using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>
/// Erasure and anonymisation of an account (F19). Must run under the System session. Notifications, preferences, sessions
/// and sign-in data are always deleted. The identity (name, user name, e-mail, phone) is anonymised unless official
/// records the college must keep — attempts and grades, appeals, issued documents, owned modules — still refer to the
/// person; then the request is completed as restricted and lists what was kept. Consent records are kept as proof.
/// </summary>
internal sealed class AccountEraser(ApecShieldDbContext db, TimeProvider time)
{
    public const string AnonymisedName = "Deleted user";

    public async Task<ErasureOutcome> EraseAsync(Guid userId, CancellationToken cancellationToken)
    {
        await DeleteAuxiliaryAsync(userId, cancellationToken);
        var kept = await KeptRecordsAsync(userId, cancellationToken);
        if (kept.Count == 0)
        {
            await db.Set<Domain.Groups.StudentGroupMember>().Where(m => m.StudentId == userId).ExecuteDeleteAsync(cancellationToken);
            await db.ModuleStudents.Where(m => m.StudentId == userId).ExecuteDeleteAsync(cancellationToken);
            await AnonymiseAsync(userId, cancellationToken);
        }

        return new ErasureOutcome(kept.Count > 0, kept);
    }

    /// <summary>Replaces the identity with a placeholder and closes the account; the row stays for the records that refer to it.</summary>
    public async Task AnonymiseAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, cancellationToken);
        var now = time.GetUtcNow();
        var placeholder = $"deleted-{userId:N}";
        user.UserName = placeholder;
        user.NormalizedUserName = placeholder.ToUpperInvariant();
        user.FullName = AnonymisedName;
        user.Email = null;
        user.NormalizedEmail = null;
        user.EmailConfirmed = false;
        user.PhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.PasswordHash = null;
        user.TwoFactorEnabled = false;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.IsActive = false;
        user.DeactivatedAt ??= now;
        user.AnonymisedAt = now;
        await DeleteAuxiliaryAsync(userId, cancellationToken);
        await db.UserTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.UserLogins.Where(l => l.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.UserClaims.Where(c => c.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task DeleteAuxiliaryAsync(Guid userId, CancellationToken cancellationToken)
    {
        await db.Notifications.Where(n => n.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.NotificationPreferences.Where(p => p.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.NotificationDeliveries.Where(d => d.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.RefreshTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken);
    }

    private async Task<List<string>> KeptRecordsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var kept = new List<string>();
        if (await db.Attempts.IgnoreQueryFilters().AnyAsync(a => a.StudentId == userId, cancellationToken))
        {
            kept.Add("attempts");
        }

        if (await db.Appeals.AnyAsync(a => a.StudentId == userId, cancellationToken))
        {
            kept.Add("appeals");
        }

        if (await db.IssuedDocuments.AnyAsync(d => d.StudentId == userId || d.IssuedBy == userId, cancellationToken))
        {
            kept.Add("documents");
        }

        if (await db.Modules.IgnoreQueryFilters().AnyAsync(m => m.OwnerTeacherId == userId, cancellationToken))
        {
            kept.Add("modules");
        }

        return kept;
    }
}
