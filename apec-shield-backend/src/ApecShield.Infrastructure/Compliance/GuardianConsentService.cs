using System.Text;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;
using ApecShield.Domain.Common;
using ApecShield.Domain.Compliance;
using ApecShield.Domain.Groups;
using ApecShield.Infrastructure.Admin.BulkImport;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Identity.Tokens;
using ApecShield.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>
/// Guardian consent of minors (spec §14 #17). The consent row keeps the paper form's number and who recorded it; the
/// account's <see cref="AppUser.GuardianConsentOnFile"/> mirrors it so sign-in and the teacher's "can sign in" column need
/// no access to the consent itself. Revoking ends the student's sessions.
/// </summary>
internal sealed class GuardianConsentService(
    ApecShieldDbContext db,
    UserManager<AppUser> users,
    RefreshTokenService refreshTokens,
    ICurrentUser currentUser,
    IAuditLogger audit,
    TimeProvider time) : IGuardianConsentService
{
    public const int MaxImportRows = 2000;
    public const long MaxImportBytes = 1024 * 1024;
    private const string Entity = "GuardianConsent";

    public async Task<IReadOnlyList<GuardianConsentDto>> MissingAsync(CancellationToken cancellationToken)
    {
        var ids = await StudentsQuery().Where(u => u.IsMinor && !u.GuardianConsentOnFile && u.IsActive && u.AnonymisedAt == null)
            .OrderBy(u => u.FullName).Select(u => u.Id).Take(5000).ToListAsync(cancellationToken);
        return await ToDtosAsync(ids, cancellationToken);
    }

    public async Task<Result<GuardianConsentDto>> GetAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (!await StudentsQuery().AnyAsync(u => u.Id == studentId, cancellationToken))
        {
            return Error.NotFound("USER_NOT_FOUND");
        }

        return (await ToDtosAsync([studentId], cancellationToken))[0];
    }

    public async Task<Result<GuardianConsentDto>> RecordAsync(Guid studentId, RecordGuardianConsentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var error = await RecordOneAsync(studentId, request.DocumentRef, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(studentId, cancellationToken);
    }

    public async Task<Result<GuardianConsentDto>> RevokeAsync(Guid studentId, string reason, CancellationToken cancellationToken)
    {
        var user = await StudentsQuery().SingleOrDefaultAsync(u => u.Id == studentId, cancellationToken);
        var consent = await db.GuardianConsents.SingleOrDefaultAsync(c => c.StudentId == studentId, cancellationToken);
        if (user is null)
        {
            return Error.NotFound("USER_NOT_FOUND");
        }

        if (consent is not { ConsentOnFile: true })
        {
            return Error.Conflict(ComplianceErrors.GuardianNotOnFile);
        }

        consent.Revoke(reason.Trim(), By, time.GetUtcNow());
        user.GuardianConsentOnFile = false;
        await users.UpdateSecurityStampAsync(user);
        await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
        audit.Add(AuditActions.GuardianConsentRevoked, Entity, studentId.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(studentId, cancellationToken);
    }

    public async Task<Result<GuardianConsentImportResultDto>> ImportAsync(Stream csv, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(csv);
        using var buffer = new MemoryStream();
        await csv.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length is 0 or > MaxImportBytes)
        {
            return Error.Validation("IMPORT_FILE_SIZE_INVALID");
        }

        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(buffer.ToArray()).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return Error.Validation("IMPORT_FILE_ENCODING", detail: "Save the CSV as UTF-8.");
        }

        var firstLine = text.Split('\n', 2)[0];
        var rows = StudentFileReader.ParseCsv(text, firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',');
        if (rows.Count < 2 || rows[0].Length < 2 || !rows[0][0].Contains("user", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation("IMPORT_HEADER_INVALID", detail: "Expected columns: UserName, DocumentRef.");
        }

        if (rows.Count - 1 > MaxImportRows)
        {
            return Error.Validation("IMPORT_TOO_MANY_ROWS", detail: $"At most {MaxImportRows} rows per file.");
        }

        var errors = new List<GuardianConsentImportErrorDto>();
        var recorded = 0;
        for (var i = 1; i < rows.Count; i++)
        {
            var cells = rows[i];
            if (cells.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var userName = cells[0].Trim();
            var document = cells.Length > 1 ? cells[1].Trim() : string.Empty;
            var normalized = users.NormalizeName(userName);
            var id = await StudentsQuery().Where(u => u.NormalizedUserName == normalized).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken);
            var error = id is null ? Error.NotFound("USER_NOT_FOUND") : await RecordOneAsync(id.Value, document, cancellationToken);
            if (error is null)
            {
                recorded++;
            }
            else
            {
                errors.Add(new GuardianConsentImportErrorDto(i + 1, error.Code));
            }
        }

        audit.Add(AuditActions.GuardianConsentImported, Entity, null, new { recorded, refused = errors.Count });
        await db.SaveChangesAsync(cancellationToken);
        return new GuardianConsentImportResultDto(recorded, errors);
    }

    private Guid By => currentUser.UserId ?? Guid.Empty;

    private async Task<Error?> RecordOneAsync(Guid studentId, string documentRef, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(documentRef) || documentRef.Trim().Length > DomainLimits.GuardianDocumentRef)
        {
            return Error.Validation("GUARDIAN_CONSENT_DOCUMENT_REQUIRED", [new FieldError("documentRef", "GUARDIAN_CONSENT_DOCUMENT_REQUIRED")]);
        }

        var user = await StudentsQuery().SingleOrDefaultAsync(u => u.Id == studentId && u.AnonymisedAt == null, cancellationToken);
        if (user is null)
        {
            return Error.NotFound("USER_NOT_FOUND");
        }

        if (!user.IsMinor)
        {
            return Error.Conflict(ComplianceErrors.GuardianNotMinor);
        }

        var consent = db.GuardianConsents.Local.SingleOrDefault(c => c.StudentId == studentId)
            ?? await db.GuardianConsents.SingleOrDefaultAsync(c => c.StudentId == studentId, cancellationToken);
        if (consent is null)
        {
            consent = GuardianConsent.Record(studentId, documentRef.Trim(), By, time.GetUtcNow());
            db.GuardianConsents.Add(consent);
        }
        else
        {
            consent.Renew(documentRef.Trim(), By, time.GetUtcNow());
        }

        user.GuardianConsentOnFile = true;
        audit.Add(AuditActions.GuardianConsentRecorded, Entity, studentId.ToString());
        return null;
    }

    private IQueryable<AppUser> StudentsQuery() =>
        from u in db.Users
        join ur in db.UserRoles on u.Id equals ur.UserId
        join r in db.Roles on ur.RoleId equals r.Id
        where r.Name == Roles.Student
        select u;

    private async Task<List<GuardianConsentDto>> ToDtosAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        var people = await (from u in db.Users.AsNoTracking()
                            where ids.Contains(u.Id)
                            join m in db.Set<StudentGroupMember>() on u.Id equals m.StudentId into memberships
                            from m in memberships.DefaultIfEmpty()
                            join g in db.StudentGroups on m.GroupId equals g.Id into groups
                            from g in groups.DefaultIfEmpty()
                            select new { u.Id, u.FullName, u.UserName, u.IsMinor, GroupName = g == null ? null : g.Name })
            .ToListAsync(cancellationToken);
        var consents = await db.GuardianConsents.AsNoTracking().Where(c => ids.Contains(c.StudentId))
            .ToDictionaryAsync(c => c.StudentId, cancellationToken);
        return ids.Select(id => people.First(p => p.Id == id)).Select(p =>
        {
            var c = consents.GetValueOrDefault(p.Id);
            return new GuardianConsentDto(p.Id, p.FullName, p.UserName!, p.GroupName, p.IsMinor, c?.ConsentOnFile == true, c?.DocumentRef,
                c?.RecordedAt, c?.RevokedAt, c?.RevokeReason);
        }).ToList();
    }
}
