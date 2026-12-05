using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Access;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>The module gradebook (F11). Changes need the Grade permission (owner or Grader; checked by the endpoint).</summary>
internal sealed class GradebookService(
    ApecShieldDbContext db,
    ModuleAccess access,
    IModuleAccessPolicy policy,
    GradebookReader reader,
    StudentGradebook student,
    INotificationPublisher notifications,
    TimeProvider time,
    IAuditLogger audit) : IGradebookService
{
    private const string Entity = "Module";

    public async Task<Result<GradebookDto>> GetAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        var module = await access.Modules().AsNoTracking().SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        return module is null ? Error.NotFound(ModuleService.NotFoundCode) : await reader.LoadAsync(module, cancellationToken);
    }

    public async Task<Result<GradebookDto>> SaveItemsAsync(Guid moduleId, SaveGradebookItemsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await access.Modules(ModulePermission.Grade, includeArchived: false).SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        if (module is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var requested = request.Items.Select(i => i.TestId).ToList();
        var valid = await db.Tests.Where(t => t.ModuleId == moduleId && requested.Contains(t.Id) && t.Kind != TestKind.Practice)
            .Select(t => t.Id).ToListAsync(cancellationToken);
        if (valid.Count != requested.Count)
        {
            return Error.Validation(GradebookErrors.ItemTestInvalidCode, [new FieldError("items", GradebookErrors.ItemTestInvalidCode)]);
        }

        if (await ApplyScaleAsync(module, request.GradingScaleId, cancellationToken) is { } scaleError)
        {
            return scaleError;
        }

        var items = await db.GradebookItems.Where(i => i.ModuleId == moduleId).ToListAsync(cancellationToken);
        db.GradebookItems.RemoveRange(items.Where(i => !requested.Contains(i.TestId)));
        for (var position = 0; position < request.Items.Count; position++)
        {
            var wanted = request.Items[position];
            if (items.Find(i => i.TestId == wanted.TestId) is { } existing)
            {
                existing.Update(wanted.Weight, wanted.Aggregation, position);
            }
            else
            {
                db.GradebookItems.Add(GradebookItem.Create(moduleId, wanted.TestId, wanted.Weight, wanted.Aggregation, position));
            }
        }

        audit.Add(AuditActions.GradebookItemsChanged, Entity, moduleId.ToString(), new
        {
            items = request.Items.Select(i => new { i.TestId, i.Weight, Aggregation = i.Aggregation.ToString() }).ToList(),
            scale = module.GradingScaleId,
        });
        await db.SaveChangesAsync(cancellationToken);
        return await reader.LoadAsync(module, cancellationToken);
    }

    public async Task<Result<GradebookRowDto>> AdjustAsync(Guid moduleId, Guid studentId, AdjustGradeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await access.Modules(ModulePermission.Grade, includeArchived: false).AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        if (module is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        if (!await db.ModuleStudents.AnyAsync(s => s.ModuleId == moduleId && s.StudentId == studentId, cancellationToken))
        {
            return Error.NotFound(GradebookErrors.StudentNotInModuleCode);
        }

        var adjustment = await db.GradeAdjustments.SingleOrDefaultAsync(a => a.ModuleId == moduleId && a.StudentId == studentId, cancellationToken);
        var before = adjustment is null ? null : new { adjustment.AdjustedPercent, adjustment.Comment };
        if (request.Remove)
        {
            if (adjustment is not null)
            {
                db.GradeAdjustments.Remove(adjustment);
                audit.Add(AuditActions.GradeAdjustmentRemoved, Entity, moduleId.ToString(), new { studentId, before });
            }
        }
        else if (adjustment is null)
        {
            db.GradeAdjustments.Add(GradeAdjustment.Create(moduleId, studentId, request.AdjustedPercent, request.Comment!, access.TeacherId));
            audit.Add(AuditActions.GradeAdjusted, Entity, moduleId.ToString(), new { studentId, before, after = request.AdjustedPercent });
        }
        else
        {
            adjustment.Set(request.AdjustedPercent, request.Comment!, access.TeacherId);
            audit.Add(AuditActions.GradeAdjusted, Entity, moduleId.ToString(), new { studentId, before, after = request.AdjustedPercent });
        }

        await db.SaveChangesAsync(cancellationToken);
        var gradebook = await reader.LoadAsync(module, cancellationToken);
        return gradebook.Students.Single(s => s.StudentId == studentId);
    }

    public async Task<Result<PublishResultDto>> PublishAsync(Guid moduleId, Guid testId, bool publish, CancellationToken cancellationToken)
    {
        var visible = access.Modules(ModulePermission.Grade);
        var item = await db.GradebookItems.SingleOrDefaultAsync(i => i.ModuleId == moduleId && i.TestId == testId
            && visible.Any(m => m.Id == i.ModuleId), cancellationToken);
        if (item is null)
        {
            return Error.NotFound(GradebookErrors.ItemNotFoundCode);
        }

        var students = new List<Guid>();
        if (publish)
        {
            item.Publish(time.GetUtcNow(), access.TeacherId);
            students = await db.ModuleStudents.Where(s => s.ModuleId == moduleId).Select(s => s.StudentId).ToListAsync(cancellationToken);
        }
        else
        {
            item.Unpublish();
        }

        audit.Add(publish ? AuditActions.GradesPublished : AuditActions.GradesUnpublished, Entity, moduleId.ToString(),
            new { testId, students = students.Count });
        await db.SaveChangesAsync(cancellationToken);
        if (students.Count > 0)
        {
            await notifications.PublishAsync(new NotificationMessage(NotificationTypes.GradesPublished, students,
                new Dictionary<string, string>(StringComparer.Ordinal) { ["moduleId"] = moduleId.ToString(), ["testId"] = testId.ToString() }),
                cancellationToken);
        }

        return new PublishResultDto(testId, item.GradesPublishedAt, students.Count);
    }

    public async Task<Result<FileDownload>> ExportAsync(Guid moduleId, string language, CancellationToken cancellationToken)
    {
        var module = await access.Modules().AsNoTracking().SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        if (module is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var gradebook = await reader.LoadAsync(module, cancellationToken);
        await audit.WriteAsync(AuditActions.GradebookExported, Entity, moduleId.ToString(), new { language }, cancellationToken: cancellationToken);
        return GradebookExport.Build(module, gradebook, language, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
    }

    public Task<StudentGradebookDto> MineAsync(Guid studentId, CancellationToken cancellationToken) =>
        student.LoadAsync(studentId, cancellationToken);

    /// <summary>Changing the module's scale is a module setting: owner only (ManageModule), a Grader gets 403.</summary>
    private async Task<Error?> ApplyScaleAsync(Module module, Guid? scaleId, CancellationToken cancellationToken)
    {
        if (scaleId == module.GradingScaleId)
        {
            return null;
        }

        if (!await policy.CanAsync(module.Id, ModulePermission.ManageModule, cancellationToken))
        {
            return ModuleAccessErrors.PermissionDenied;
        }

        if (scaleId is { } id && !await db.GradingScales.AnyAsync(s => s.Id == id, cancellationToken))
        {
            return Error.Validation(GradebookErrors.ScaleNotFoundCode, [new FieldError("gradingScaleId", GradebookErrors.ScaleNotFoundCode)]);
        }

        module.UseGradingScale(scaleId);
        return null;
    }
}
