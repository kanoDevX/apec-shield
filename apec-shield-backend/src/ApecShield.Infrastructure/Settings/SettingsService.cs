using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;
using ApecShield.Domain.Settings;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Settings;

/// <inheritdoc cref="ISettingsService"/>
internal sealed class SettingsService(
    ApecShieldDbContext db,
    ISystemSettings settings,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IOptions<CollegeOptions> college,
    TimeProvider time) : ISettingsService
{
    public const string NotFoundCode = "SETTING_NOT_FOUND";
    public const string ScaleUnknownCode = "SETTING_GRADING_SCALE_UNKNOWN";
    public const string PolicyTextMissingCode = "PRIVACY_POLICY_TEXT_MISSING";

    public async Task<IReadOnlyList<SettingDto>> ListAsync(CancellationToken cancellationToken)
    {
        var stored = await db.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, StringComparer.Ordinal, cancellationToken);
        return SettingKeys.All.Select(d => ToDto(d, stored.GetValueOrDefault(d.Key))).ToList();
    }

    public async Task<Result<SettingDto>> SetAsync(string key, UpdateSettingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (SettingKeys.Find(key) is not { } definition)
        {
            return Error.NotFound(NotFoundCode);
        }

        var value = string.Empty;
        string? error = null;
        if (!string.IsNullOrWhiteSpace(request.Value))
        {
            error = SettingValues.Normalize(definition, request.Value, out value)
                ?? await CheckReferenceAsync(definition.Key, value, cancellationToken);
        }

        if (error is not null)
        {
            return Error.Validation(error, [new FieldError("value", error)]);
        }

        var row = await db.SystemSettings.SingleOrDefaultAsync(s => s.Key == key, cancellationToken);
        var before = row?.Value is { Length: > 0 } old ? old : definition.Default;
        var by = currentUser.UserId;
        if (value.Length == 0)
        {
            if (row is not null)
            {
                db.SystemSettings.Remove(row);
            }
        }
        else if (row is null)
        {
            row = SystemSetting.Create(key, value, by, time.GetUtcNow());
            db.SystemSettings.Add(row);
        }
        else
        {
            row.Set(value, by, time.GetUtcNow());
        }

        audit.Add(AuditActions.SettingChanged, "Setting", key, new { before, after = value.Length > 0 ? value : definition.Default });
        await db.SaveChangesAsync(cancellationToken);
        settings.Invalidate();
        return ToDto(definition, value.Length == 0 ? null : row);
    }

    public async Task<PublicInfoDto> PublicInfoAsync(CancellationToken cancellationToken)
    {
        async Task<string> Get(string key) => await settings.GetAsync(key, cancellationToken);
        var logo = await Get(SettingKeys.CollegeLogoFileId);
        return new PublicInfoDto(await settings.CollegeNameAsync(college.Value, cancellationToken), await Get(SettingKeys.CollegeLegalName),
            await Get(SettingKeys.CollegeAddress), await Get(SettingKeys.CollegeBin), await Get(SettingKeys.CollegeContactEmail),
            await Get(SettingKeys.CollegeContactPhone), await Get(SettingKeys.CollegeDataProtectionContact),
            logo.Length > 0 ? logo : null, await settings.TimeZoneIdAsync(college.Value, cancellationToken),
            await settings.GetIntAsync(SettingKeys.PrivacyPolicyVersion, cancellationToken) ?? 0);
    }

    /// <summary>A default grading scale must exist; a privacy version can be put in force only once its text is written.</summary>
    private async Task<string?> CheckReferenceAsync(string key, string value, CancellationToken cancellationToken)
    {
        if (string.Equals(key, SettingKeys.GradingDefaultScaleId, StringComparison.Ordinal))
        {
            var id = Guid.Parse(value);
            return await db.GradingScales.AnyAsync(s => s.Id == id, cancellationToken) ? null : ScaleUnknownCode;
        }

        if (string.Equals(key, SettingKeys.PrivacyPolicyVersion, StringComparison.Ordinal) && !string.Equals(value, "0", StringComparison.Ordinal))
        {
            var version = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            return await db.LegalDocuments.AnyAsync(d => d.Kind == LegalDocumentKind.Privacy && d.Version == version, cancellationToken)
                ? null
                : PolicyTextMissingCode;
        }

        return null;
    }

    private static SettingDto ToDto(SettingDefinition definition, SystemSetting? row) =>
        new(definition.Key, definition.Kind, row?.Value is { Length: > 0 } value ? value : definition.Default, definition.Default,
            row is null, definition.IsPublic, row?.UpdatedAt);
}
