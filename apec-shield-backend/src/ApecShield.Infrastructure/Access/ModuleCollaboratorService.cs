using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Collaborators;
using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Access;

/// <summary>Co-teachers of a module (F15). Only the owner changes them (checked by the endpoint and again here).</summary>
internal sealed class ModuleCollaboratorService(ApecShieldDbContext db, ModuleAccess access, IAuditLogger audit)
    : IModuleCollaboratorService
{
    private const string Entity = "Module";

    public async Task<Result<IReadOnlyList<CollaboratorDto>>> ListAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        if (!await access.Modules().AnyAsync(m => m.Id == moduleId, cancellationToken))
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var rows = await (from c in db.ModuleCollaborators.AsNoTracking()
                          join u in db.Users on c.TeacherId equals u.Id
                          where c.ModuleId == moduleId
                          orderby u.FullName
                          select new CollaboratorDto(u.Id, u.FullName, u.UserName!, c.Role, c.CreatedAt))
            .ToListAsync(cancellationToken);
        return Result<IReadOnlyList<CollaboratorDto>>.Success(rows);
    }

    public async Task<Result<CollaboratorDto>> AddAsync(Guid moduleId, SaveCollaboratorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await OwnedModuleAsync(moduleId, cancellationToken);
        if (module is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var teacher = await ActiveTeachers().Where(u => u.Id == request.TeacherId)
            .Select(u => new { u.Id, u.FullName, u.UserName }).SingleOrDefaultAsync(cancellationToken);
        if (teacher is null || teacher.Id == module.OwnerTeacherId)
        {
            return Error.Validation(CollaboratorErrors.TeacherNotFoundCode,
                [new FieldError("teacherId", CollaboratorErrors.TeacherNotFoundCode)]);
        }

        var existing = await db.ModuleCollaborators.Where(c => c.ModuleId == moduleId).Select(c => c.TeacherId).ToListAsync(cancellationToken);
        if (existing.Contains(teacher.Id))
        {
            return Error.Conflict(CollaboratorErrors.ExistsCode);
        }

        if (existing.Count >= DomainLimits.MaxCollaboratorsPerModule)
        {
            return Error.Conflict(CollaboratorErrors.LimitCode);
        }

        var collaborator = ModuleCollaborator.Create(module, teacher.Id, request.Role, access.TeacherId);
        db.ModuleCollaborators.Add(collaborator);
        audit.Add(AuditActions.CollaboratorAdded, Entity, moduleId.ToString(), new { teacherId = teacher.Id, role = request.Role.ToString() });
        await db.SaveChangesAsync(cancellationToken);
        return new CollaboratorDto(teacher.Id, teacher.FullName, teacher.UserName ?? string.Empty, collaborator.Role, collaborator.CreatedAt);
    }

    public async Task<Result<CollaboratorDto>> ChangeRoleAsync(Guid moduleId, Guid teacherId, ChangeCollaboratorRoleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await OwnedModuleAsync(moduleId, cancellationToken) is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var collaborator = await db.ModuleCollaborators.SingleOrDefaultAsync(c => c.ModuleId == moduleId && c.TeacherId == teacherId,
            cancellationToken);
        if (collaborator is null)
        {
            return Error.NotFound(CollaboratorErrors.NotFoundCode);
        }

        var before = collaborator.Role;
        collaborator.ChangeRole(request.Role);
        audit.Add(AuditActions.CollaboratorRoleChanged, Entity, moduleId.ToString(),
            new { teacherId, before = before.ToString(), after = request.Role.ToString() });
        await db.SaveChangesAsync(cancellationToken);
        var user = await db.Users.AsNoTracking().Where(u => u.Id == teacherId).Select(u => new { u.FullName, u.UserName })
            .SingleAsync(cancellationToken);
        return new CollaboratorDto(teacherId, user.FullName, user.UserName ?? string.Empty, collaborator.Role, collaborator.CreatedAt);
    }

    public async Task<Result> RemoveAsync(Guid moduleId, Guid teacherId, CancellationToken cancellationToken)
    {
        if (await OwnedModuleAsync(moduleId, cancellationToken) is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var collaborator = await db.ModuleCollaborators.SingleOrDefaultAsync(c => c.ModuleId == moduleId && c.TeacherId == teacherId,
            cancellationToken);
        if (collaborator is null)
        {
            return Error.NotFound(CollaboratorErrors.NotFoundCode);
        }

        db.ModuleCollaborators.Remove(collaborator);
        audit.Add(AuditActions.CollaboratorRemoved, Entity, moduleId.ToString(), new { teacherId, role = collaborator.Role.ToString() });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private Task<Module?> OwnedModuleAsync(Guid moduleId, CancellationToken cancellationToken) =>
        access.Modules(ModulePermission.ManageCollaborators, includeArchived: false).SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);

    private IQueryable<AppUser> ActiveTeachers() =>
        db.Users.Where(u => u.IsActive && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == RoleSeed.TeacherId));
}
