using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Admin.BulkImport;
using ApecShield.Domain.Common;
using ApecShield.Domain.Groups;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Identity.Passwords;
using ApecShield.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Admin.BulkImport;

/// <summary>
/// Two-step student import: <see cref="PreviewAsync"/> validates the file and keeps the validated rows
/// for 10 minutes; <see cref="ConfirmAsync"/> creates all accounts in one transaction and keeps an
/// encrypted credential slip in memory for one download within 10 minutes. Temporary passwords are
/// never written to the database or logs.
/// </summary>
internal sealed class BulkStudentImportService(
    ApecShieldDbContext db,
    ILookupNormalizer normalizer,
    TemporaryPasswordHasher temporaryHasher,
    IMemoryCache cache,
    IDataProtectionProvider protection,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IOptions<CollegeOptions> college,
    TimeProvider time) : IBulkStudentImportService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly IDataProtector _slipProtector = protection.CreateProtector("ApecShield.CredentialSlip.v1");

    private sealed record PendingImport(Guid AdminId, IReadOnlyList<BulkImportRowDto> Rows);

    public async Task<Result<BulkImportPreviewDto>> PreviewAsync(Stream file, string fileName, CancellationToken cancellationToken)
    {
        var read = await StudentFileReader.ReadAsync(file, fileName, cancellationToken);
        if (!read.IsSuccess)
        {
            return read.Error;
        }

        var groups = await db.StudentGroups.Where(g => !g.IsArchived).Select(g => g.Name).ToListAsync(cancellationToken);
        var existingGroups = new HashSet<string>(groups, StringComparer.OrdinalIgnoreCase);
        var taken = await TakenNamesAsync(cancellationToken);

        var rows = new List<BulkImportRowDto>();
        foreach (var row in read.Value)
        {
            var errors = new List<string>();
            if (row.FullName.Length == 0)
            {
                errors.Add("FULL_NAME_REQUIRED");
            }
            else if (row.FullName.Length > DomainLimits.FullName)
            {
                errors.Add("FULL_NAME_TOO_LONG");
            }

            if (row.GroupName is { Length: > DomainLimits.GroupName })
            {
                errors.Add("GROUP_NAME_TOO_LONG");
            }

            if (row.IsMinor is null)
            {
                errors.Add("IS_MINOR_INVALID");
            }

            var language = row.PreferredLanguage ?? LanguageCodes.English;
            if (!LanguageCodes.IsSupported(language))
            {
                errors.Add("LANGUAGE_UNSUPPORTED");
            }

            var userName = string.Empty;
            if (errors.Count == 0)
            {
                userName = UserNameSuggester.Suggest(row.FullName, taken.Contains);
                taken.Add(userName);
            }

            rows.Add(new BulkImportRowDto(row.RowNumber, row.FullName, row.GroupName, language, userName, errors, row.IsMinor == true));
        }

        var newGroups = rows.Where(r => r.Errors.Count == 0 && r.GroupName is not null && !existingGroups.Contains(r.GroupName))
            .Select(r => r.GroupName!).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();

        var importId = Guid.NewGuid();
        cache.Set(ImportKey(importId), new PendingImport(AdminId(), rows), Lifetime);
        return new BulkImportPreviewDto(importId, rows.Count, rows.Count(r => r.Errors.Count == 0), rows, newGroups);
    }

    public async Task<Result<BulkImportResultDto>> ConfirmAsync(Guid importId, string slipLanguage, CancellationToken cancellationToken)
    {
        if (!cache.TryGetValue(ImportKey(importId), out PendingImport? pending) || pending is null || pending.AdminId != AdminId())
        {
            return Error.NotFound("IMPORT_NOT_FOUND");
        }

        cache.Remove(ImportKey(importId)); // a preview can be confirmed once
        var valid = pending.Rows.Where(r => r.Errors.Count == 0).ToList();
        if (valid.Count == 0)
        {
            return Error.Validation("IMPORT_NOTHING_TO_CREATE");
        }

        var now = time.GetUtcNow();
        var accounts = BuildAccounts(valid, await TakenNamesAsync(cancellationToken), now);
        await PersistAsync(accounts, now, cancellationToken);

        var token = Guid.NewGuid();
        cache.Set(SlipKey(token), new PendingSlip(_slipProtector.Protect(RenderSlip(accounts, slipLanguage))), Lifetime);
        return new BulkImportResultDto(accounts.Count, token, now.Add(Lifetime));
    }

    public Result<CredentialSlip> TakeSlip(Guid slipToken)
    {
        var key = SlipKey(slipToken);
        // TryTake is atomic, so two concurrent requests cannot both download the slip.
        if (!cache.TryGetValue(key, out PendingSlip? pending) || pending?.TryTake() is not { } protectedSlip)
        {
            return Error.NotFound("SLIP_NOT_FOUND");
        }

        cache.Remove(key);
        var fileName = $"credential-slips-{time.GetUtcNow():yyyyMMdd-HHmm}.html";
        return new CredentialSlip(fileName, "text/html; charset=utf-8", _slipProtector.Unprotect(protectedSlip));
    }

    private List<NewAccount> BuildAccounts(IReadOnlyList<BulkImportRowDto> rows, HashSet<string> taken, DateTimeOffset now)
    {
        var accounts = rows.Select(row =>
        {
            // Names may have been taken since the preview: re-check.
            var userName = taken.Contains(row.SuggestedUserName)
                ? UserNameSuggester.Suggest(row.FullName, taken.Contains)
                : row.SuggestedUserName;
            taken.Add(userName);
            var user = new AppUser
            {
                UserName = userName,
                NormalizedUserName = normalizer.NormalizeName(userName),
                FullName = row.FullName,
                PreferredLanguage = LanguageCodes.ToContentLanguage(row.PreferredLanguage),
                IsMinor = row.IsMinor,
                MustChangePassword = true,
                LockoutEnabled = true,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                ConcurrencyStamp = Guid.NewGuid().ToString(),
                CreatedAt = now,
            };
            return new NewAccount(row, user, TemporaryPasswords.Generate());
        }).ToList();

        // Hashing dominates the cost; temporary passwords use the faster hasher (see TemporaryPasswordHasher).
        Parallel.ForEach(accounts, a => a.User.PasswordHash = temporaryHasher.Hash(a.User, a.Password));
        return accounts;
    }

    private async Task PersistAsync(List<NewAccount> accounts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var groups = await db.StudentGroups.Include(g => g.Members).Where(g => !g.IsArchived).ToListAsync(cancellationToken);
        var byName = groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            foreach (var (row, user, _) in accounts)
            {
                db.Users.Add(user); // generates the sequential GUID key used below
                db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = RoleSeed.StudentId });
                if (row.GroupName is not { } groupName)
                {
                    continue;
                }

                if (!byName.TryGetValue(groupName, out var group))
                {
                    group = StudentGroup.Create(groupName, now.Year);
                    db.StudentGroups.Add(group);
                    byName[groupName] = group;
                }

                group.AddMember(user.Id);
            }

            audit.Add(AuditActions.StudentsBulkImported, "User", null, new { created = accounts.Count });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private byte[] RenderSlip(List<NewAccount> accounts, string slipLanguage)
    {
        var language = LanguageCodes.IsSupported(slipLanguage) ? slipLanguage : LanguageCodes.English;
        var settings = college.Value;
        return CredentialSlipRenderer.Render(
            accounts.Select(a => new CredentialSlipRenderer.Entry(a.User.FullName, a.Row.GroupName, a.User.UserName!, a.Password)).ToList(),
            language, settings.PlatformUrl, settings.Name);
    }

    /// <summary>A protected slip that can be taken exactly once.</summary>
    private sealed class PendingSlip(byte[] protectedContent)
    {
        private byte[]? _content = protectedContent;

        public byte[]? TryTake() => Interlocked.Exchange(ref _content, null);
    }

    private sealed record NewAccount(BulkImportRowDto Row, AppUser User, string Password);

    private Guid AdminId() => currentUser.UserId ?? Guid.Empty;

    private async Task<HashSet<string>> TakenNamesAsync(CancellationToken cancellationToken) =>
        new(await db.Users.Select(u => u.UserName!).ToListAsync(cancellationToken), StringComparer.OrdinalIgnoreCase);

    private static string ImportKey(Guid id) => $"bulk-import:{id:N}";

    private static string SlipKey(Guid id) => $"credential-slip:{id:N}";
}
