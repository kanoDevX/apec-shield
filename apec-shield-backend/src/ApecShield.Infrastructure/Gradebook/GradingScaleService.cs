using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Gradebook;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>Grading scales (F11). Exactly one scale is the default; it cannot be deleted.</summary>
internal sealed class GradingScaleService(ApecShieldDbContext db, IAuditLogger audit) : IGradingScaleService
{
    private const string Entity = "GradingScale";

    public async Task<IReadOnlyList<GradingScaleDto>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await db.GradingScales.AsNoTracking()
            .Select(s => new { Scale = s, Modules = db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).Count(m => m.GradingScaleId == s.Id) })
            .ToListAsync(cancellationToken);
        return rows.OrderByDescending(r => r.Scale.IsDefault).ThenBy(r => r.Scale.Name, StringComparer.CurrentCulture)
            .Select(r => ToDto(r.Scale, r.Modules)).ToList();
    }

    public async Task<Result<GradingScaleDto>> CreateAsync(SaveGradingScaleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await NameTakenAsync(request.Name, null, cancellationToken))
        {
            return Error.Conflict(GradebookErrors.ScaleNameTakenCode);
        }

        var scale = GradingScale.Create(request.Name, ToBands(request));
        db.GradingScales.Add(scale);
        if (request.IsDefault)
        {
            await MakeDefaultAsync(scale, cancellationToken);
        }

        audit.Add(AuditActions.GradingScaleCreated, Entity, scale.Id.ToString(), new { scale.Name, scale.Bands, scale.IsDefault });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(scale, 0);
    }

    public async Task<Result<GradingScaleDto>> UpdateAsync(Guid id, SaveGradingScaleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scale = await db.GradingScales.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (scale is null)
        {
            return Error.NotFound(GradebookErrors.ScaleNotFoundCode);
        }

        if (await NameTakenAsync(request.Name, id, cancellationToken))
        {
            return Error.Conflict(GradebookErrors.ScaleNameTakenCode);
        }

        var before = new { scale.Name, scale.Bands, scale.IsDefault };
        scale.Update(request.Name, ToBands(request));
        if (request.IsDefault && !scale.IsDefault)
        {
            await MakeDefaultAsync(scale, cancellationToken);
        }

        audit.Add(AuditActions.GradingScaleUpdated, Entity, id.ToString(), new { before, after = new { scale.Name, scale.Bands, scale.IsDefault } });
        await db.SaveChangesAsync(cancellationToken);
        var modules = await db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).CountAsync(m => m.GradingScaleId == id, cancellationToken);
        return ToDto(scale, modules);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var scale = await db.GradingScales.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (scale is null)
        {
            return Error.NotFound(GradebookErrors.ScaleNotFoundCode);
        }

        if (scale.IsDefault)
        {
            return Error.Conflict(GradebookErrors.ScaleDefaultCode);
        }

        if (await db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AnyAsync(m => m.GradingScaleId == id, cancellationToken))
        {
            return Error.Conflict(GradebookErrors.ScaleInUseCode);
        }

        db.GradingScales.Remove(scale);
        audit.Add(AuditActions.GradingScaleDeleted, Entity, id.ToString(), new { scale.Name });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public static GradingScaleDto ToDto(GradingScale scale, int modules) =>
        new(scale.Id, scale.Name, scale.IsDefault, scale.Bands.Select(b => new GradeBandDto(b.MinPercent, b.Letter, b.Gpa, b.Traditional)).ToList(),
            modules);

    /// <summary>The previous default loses the flag first (filtered unique index: one default).</summary>
    private async Task MakeDefaultAsync(GradingScale scale, CancellationToken cancellationToken)
    {
        var previous = await db.GradingScales.Where(s => s.IsDefault && s.Id != scale.Id).ToListAsync(cancellationToken);
        previous.ForEach(s => s.SetDefault(false));
        if (previous.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        scale.SetDefault(true);
    }

    private static List<GradeBand> ToBands(SaveGradingScaleRequest request) =>
        request.Bands.Select(b => new GradeBand(b.MinPercent, b.Letter, b.Gpa, b.Traditional)).ToList();

    private Task<bool> NameTakenAsync(string name, Guid? except, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim();
        return db.GradingScales.AnyAsync(s => s.Name == trimmed && s.Id != except, cancellationToken);
    }
}
