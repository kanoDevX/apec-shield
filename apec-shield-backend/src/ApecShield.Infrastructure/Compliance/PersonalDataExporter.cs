using System.IO.Compression;
using System.Text;
using System.Text.Json;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>
/// Collects a person's data (F19) into a zip: <c>data.json</c> (everything), <c>summary.pdf</c> (what is held, by category)
/// and <c>README.txt</c>. Must run under the System session.
/// </summary>
internal sealed class PersonalDataExporter(ApecShieldDbContext db, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public async Task<byte[]> BuildAsync(Guid userId, string language, CancellationToken cancellationToken)
    {
        var data = await CollectAsync(userId, cancellationToken);
        var json = JsonSerializer.SerializeToUtf8Bytes(data, Json);
        var pdf = PersonalDataSummaryPdf.Render(data, language, time.GetUtcNow());
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            await AddAsync(zip, "data.json", json, cancellationToken);
            await AddAsync(zip, "summary.pdf", pdf, cancellationToken);
            await AddAsync(zip, "README.txt", Encoding.UTF8.GetBytes(
                "APEC Shield personal data export.\ndata.json - all data held about you, machine-readable (JSON).\n"
                + "summary.pdf - a summary by category.\n"), cancellationToken);
        }

        return buffer.ToArray();
    }

    private async Task<PersonalData> CollectAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, cancellationToken);
        var roles = await db.UserRoles.Where(r => r.UserId == userId)
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!).ToListAsync(cancellationToken);
        var groups = await db.Set<Domain.Groups.StudentGroupMember>().Where(m => m.StudentId == userId)
            .Join(db.StudentGroups.IgnoreQueryFilters(), m => m.GroupId, g => g.Id, (_, g) => g.Name).ToListAsync(cancellationToken);
        var modules = await db.ModuleStudents.Where(m => m.StudentId == userId)
            .Join(db.Modules.IgnoreQueryFilters(), s => s.ModuleId, m => m.Id, (_, m) => new PersonalData.ModuleRow(m.Code, m.SubjectName))
            .ToListAsync(cancellationToken);
        // Sorted in memory: EF cannot translate an OrderBy over the record constructor of the projection.
        var attempts = (await db.Attempts.IgnoreQueryFilters().AsNoTracking().Where(a => a.StudentId == userId)
            .Join(db.Tests.IgnoreQueryFilters(), a => a.TestId, t => t.Id, (a, t) => new PersonalData.AttemptRow(
                a.Id, t.Title, a.AttemptNumber, a.Status.ToString(), a.StartedAt, a.SubmittedAt ?? a.EndedAt, a.Score, a.MaxScore,
                a.ViolationCount))
            .ToListAsync(cancellationToken)).OrderBy(a => a.StartedAt).ToList();
        var attemptIds = attempts.Select(a => a.Id).ToList();
        var violations = await db.ViolationEvents.AsNoTracking().Where(v => attemptIds.Contains(v.AttemptId))
            .OrderBy(v => v.ServerTimestamp)
            .Select(v => new PersonalData.ViolationRow(v.AttemptId, v.Type.ToString(), v.ServerTimestamp, v.ActionTaken.ToString()))
            .ToListAsync(cancellationToken);
        var appeals = await db.Appeals.AsNoTracking().Where(a => a.StudentId == userId).OrderBy(a => a.CreatedAt)
            .Select(a => new PersonalData.AppealRow(a.AttemptId, a.Text, a.Status.ToString(), a.Reply, a.CreatedAt, a.ResolvedAt))
            .ToListAsync(cancellationToken);
        return new PersonalData(
            new PersonalData.Profile(user.Id, user.UserName ?? string.Empty, user.FullName, user.Email, user.PhoneNumber,
                user.PreferredLanguage.ToString(), roles, user.IsActive, user.CreatedAt, user.LastLoginAt),
            groups, modules, attempts, violations, appeals, await ConsentsAsync(userId, cancellationToken),
            await NotificationsAsync(userId, cancellationToken), await ActivityAsync(userId, cancellationToken), time.GetUtcNow());
    }

    private Task<List<PersonalData.ConsentRow>> ConsentsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ConsentRecords.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.AcceptedAt)
            .Select(c => new PersonalData.ConsentRow(c.PolicyVersion, c.Language, c.AcceptedAt)).ToListAsync(cancellationToken);

    private Task<List<PersonalData.NotificationRow>> NotificationsAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Notifications.AsNoTracking().Where(n => n.UserId == userId).OrderBy(n => n.CreatedAt)
            .Select(n => new PersonalData.NotificationRow(n.Type, n.CreatedAt, n.ReadAt)).ToListAsync(cancellationToken);

    /// <summary>The person's own actions in the audit log (latest 1000), without technical details.</summary>
    private Task<List<PersonalData.ActivityRow>> ActivityAsync(Guid userId, CancellationToken cancellationToken) =>
        db.AuditLogs.AsNoTracking().Where(a => a.ActorId == userId).OrderByDescending(a => a.At).Take(1000)
            .Select(a => new PersonalData.ActivityRow(a.Action, a.EntityType, a.At)).ToListAsync(cancellationToken);

    private static async Task AddAsync(ZipArchive zip, string name, byte[] content, CancellationToken cancellationToken)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        await using var stream = await entry.OpenAsync(cancellationToken);
        await stream.WriteAsync(content, cancellationToken);
    }
}
