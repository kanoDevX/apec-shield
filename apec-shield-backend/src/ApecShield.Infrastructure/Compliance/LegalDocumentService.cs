using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>
/// Privacy notice texts. A version somebody already accepted is frozen (what they consented to must not change): edits
/// go into a new version, which the Admin then puts in force with <c>Privacy.PolicyVersion</c>.
/// </summary>
internal sealed class LegalDocumentService(
    ApecShieldDbContext db,
    IRichTextSanitizer sanitizer,
    ISystemSettings settings,
    ICurrentUser currentUser,
    IAuditLogger audit,
    TimeProvider time) : ILegalDocumentService
{
    public const string VersionInUseCode = "LEGAL_VERSION_IN_USE";
    public const string VersionInvalidCode = "LEGAL_VERSION_INVALID";
    public const string LanguageUnsupportedCode = "LANGUAGE_UNSUPPORTED";

    public async Task<Result<LegalDocumentDto>> GetAsync(LegalDocumentKind kind, string language, int? version,
        CancellationToken cancellationToken)
    {
        var wanted = version ?? await settings.GetIntAsync(SettingKeys.PrivacyPolicyVersion, cancellationToken) ?? 0;
        var texts = await db.LegalDocuments.AsNoTracking().Where(d => d.Kind == kind && d.Version == wanted).ToListAsync(cancellationToken);
        var document = texts.Find(d => string.Equals(d.Language, language, StringComparison.Ordinal))
            ?? texts.Find(d => string.Equals(d.Language, LanguageCodes.English, StringComparison.Ordinal))
            ?? texts.FirstOrDefault();
        return document is null ? Error.NotFound(ComplianceErrors.LegalNotFound) : ToDto(document);
    }

    public async Task<IReadOnlyList<LegalDocumentDto>> ListAsync(LegalDocumentKind kind, CancellationToken cancellationToken) =>
        (await db.LegalDocuments.AsNoTracking().Where(d => d.Kind == kind).OrderByDescending(d => d.Version).ThenBy(d => d.Language)
            .ToListAsync(cancellationToken)).Select(ToDto).ToList();

    public async Task<Result<LegalDocumentDto>> SaveAsync(LegalDocumentKind kind, int version, string language,
        SaveLegalDocumentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (version is < 1 or > 10_000)
        {
            return Error.Validation(VersionInvalidCode, [new("version", VersionInvalidCode)]);
        }

        if (!LanguageCodes.IsSupported(language))
        {
            return Error.Validation(LanguageUnsupportedCode, [new("language", LanguageUnsupportedCode)]);
        }

        if (await db.ConsentRecords.AnyAsync(c => c.PolicyVersion == version, cancellationToken))
        {
            return Error.Conflict(VersionInUseCode);
        }

        var by = currentUser.UserId ?? Guid.Empty;
        var body = sanitizer.Sanitize(request.Body);
        var document = await db.LegalDocuments.SingleOrDefaultAsync(d => d.Kind == kind && d.Version == version && d.Language == language,
            cancellationToken);
        if (document is null)
        {
            document = LegalDocument.Create(kind, version, language, request.Title.Trim(), body, by, time.GetUtcNow());
            db.LegalDocuments.Add(document);
        }
        else
        {
            document.Update(request.Title.Trim(), body, by, time.GetUtcNow());
        }

        audit.Add(AuditActions.LegalDocumentSaved, "LegalDocument", document.Id.ToString(), new { kind = kind.ToString(), version, language });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(document);
    }

    private static LegalDocumentDto ToDto(LegalDocument d) => new(d.Kind, d.Version, d.Language, d.Title, d.Body, d.UpdatedAt);
}
