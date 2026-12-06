using System.Globalization;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Compliance.Legal;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Compliance;

/// <summary>
/// Legal texts in Markdown. Only published versions are public. A version that was published or accepted by anybody is
/// frozen (what people agreed to must not change): edits go into a new version, which the Admin then publishes.
/// </summary>
internal sealed class LegalDocumentService(
    ApecShieldDbContext db,
    ISystemSettings settings,
    ISettingsService settingsService,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IOptions<CollegeOptions> college,
    TimeProvider time) : ILegalDocumentService
{
    public const string VersionInUseCode = "LEGAL_VERSION_IN_USE";
    public const string VersionInvalidCode = "LEGAL_VERSION_INVALID";
    public const string LanguageUnsupportedCode = "LANGUAGE_UNSUPPORTED";

    public async Task<Result<LegalDocumentDto>> GetAsync(LegalDocumentKind kind, string language, int? version,
        CancellationToken cancellationToken)
    {
        var current = await CurrentAsync(kind, cancellationToken);
        var wanted = version ?? current;
        var texts = await db.LegalDocuments.AsNoTracking()
            .Where(d => d.Kind == kind && d.Version == wanted && d.PublishedAt != null).ToListAsync(cancellationToken);
        var document = texts.Find(d => string.Equals(d.Language, language, StringComparison.Ordinal))
            ?? texts.Find(d => string.Equals(d.Language, LanguageCodes.English, StringComparison.Ordinal))
            ?? texts.FirstOrDefault();
        return document is null
            ? Error.NotFound(ComplianceErrors.LegalNotFound)
            : await ToDtoAsync(document, current, admin: false, cancellationToken);
    }

    public async Task<IReadOnlyList<LegalVersionDto>> VersionsAsync(LegalDocumentKind kind, CancellationToken cancellationToken)
    {
        var current = await CurrentAsync(kind, cancellationToken);
        var rows = await db.LegalDocuments.AsNoTracking().Where(d => d.Kind == kind && d.PublishedAt != null)
            .Select(d => new { d.Version, d.Language, d.PublishedAt }).ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.Version).OrderByDescending(g => g.Key)
            .Select(g => new LegalVersionDto(g.Key, g.Min(r => r.PublishedAt!.Value), g.Select(r => r.Language).Order(StringComparer.Ordinal).ToList(),
                g.Key == current))
            .ToList();
    }

    public async Task<IReadOnlyList<LegalDocumentDto>> ListAsync(LegalDocumentKind kind, CancellationToken cancellationToken)
    {
        var current = await CurrentAsync(kind, cancellationToken);
        var rows = await db.LegalDocuments.AsNoTracking().Where(d => d.Kind == kind).OrderByDescending(d => d.Version).ThenBy(d => d.Language)
            .ToListAsync(cancellationToken);
        var result = new List<LegalDocumentDto>(rows.Count);
        foreach (var row in rows)
        {
            result.Add(await ToDtoAsync(row, current, admin: true, cancellationToken));
        }

        return result;
    }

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

        var document = await db.LegalDocuments.SingleOrDefaultAsync(d => d.Kind == kind && d.Version == version && d.Language == language,
            cancellationToken);
        if (document?.IsPublished == true || await IsFrozenAsync(kind, version, cancellationToken))
        {
            return Error.Conflict(VersionInUseCode);
        }

        var by = currentUser.UserId;
        if (document is null)
        {
            document = LegalDocument.Create(kind, version, language, request.Title.Trim(), request.Body.Trim(), by, time.GetUtcNow());
            db.LegalDocuments.Add(document);
        }
        else
        {
            document.Update(request.Title.Trim(), request.Body.Trim(), by, time.GetUtcNow());
        }

        audit.Add(AuditActions.LegalDocumentSaved, "LegalDocument", document.Id.ToString(), new { kind = kind.ToString(), version, language });
        await db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(document, await CurrentAsync(kind, cancellationToken), admin: true, cancellationToken);
    }

    public async Task<Result<LegalVersionDto>> PublishAsync(LegalDocumentKind kind, int version, CancellationToken cancellationToken)
    {
        if (!await db.LegalDocuments.AnyAsync(d => d.Kind == kind && d.Version == version, cancellationToken))
        {
            return Error.NotFound(ComplianceErrors.LegalNotFound);
        }

        var set = await settingsService.SetAsync(LegalKinds.VersionSetting(kind),
            new UpdateSettingRequest(version.ToString(CultureInfo.InvariantCulture)), cancellationToken);
        if (!set.IsSuccess)
        {
            return set.Error;
        }

        audit.Add(AuditActions.LegalDocumentPublished, "LegalDocument", $"{kind}:{version}", new { kind = kind.ToString(), version });
        await db.SaveChangesAsync(cancellationToken);
        return (await VersionsAsync(kind, cancellationToken)).Single(v => v.Version == version);
    }

    public CookieRegistryDto CookieRegistry() =>
        new(Application.Features.Compliance.CookieRegistry.Cookies, Application.Features.Compliance.CookieRegistry.BrowserStorage,
            ConsentBannerRequired: Application.Features.Compliance.CookieRegistry.Cookies.Any(c => c.Category != CookieCategory.StrictlyNecessary));

    private async Task<bool> IsFrozenAsync(LegalDocumentKind kind, int version, CancellationToken cancellationToken) =>
        await db.LegalDocuments.AnyAsync(d => d.Kind == kind && d.Version == version && d.PublishedAt != null, cancellationToken)
        || await db.ConsentRecords.AnyAsync(c => c.Kind == kind && c.PolicyVersion == version, cancellationToken);

    private async Task<int> CurrentAsync(LegalDocumentKind kind, CancellationToken cancellationToken) =>
        await settings.GetIntAsync(LegalKinds.VersionSetting(kind), cancellationToken) ?? 0;

    private async Task<LegalDocumentDto> ToDtoAsync(LegalDocument d, int current, bool admin, CancellationToken cancellationToken)
    {
        var values = await LegalPlaceholders.ValuesAsync(settings, college.Value, d.Language, cancellationToken);
        var html = LegalMarkdownRenderer.Render(d.BodyMarkdown, values);
        return new LegalDocumentDto(d.Kind, d.Version, d.Language, d.Title, html, d.UpdatedAt, d.PublishedAt,
            d.IsPublished && d.Version == current,
            admin ? d.BodyMarkdown : null,
            admin && d.IsTemplate,
            admin ? LegalTemplates.ReviewNotice : null);
    }
}
