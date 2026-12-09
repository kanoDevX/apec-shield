using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Admin.Modules;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

internal sealed class ModuleTransferService(ApecShieldDbContext db, IAuditLogger audit) : IModuleTransferService
{
    public async Task<PagedResult<AdminModuleDto>> ListAsync(AdminModuleListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var paging = new PageRequest(query.Page, query.PageSize);
        var modules = db.Modules.AsNoTracking();
        if (query.IncludeArchived != true)
        {
            modules = modules.Where(m => !m.IsArchived);
        }

        if (query.OwnerTeacherId is { } owner)
        {
            modules = modules.Where(m => m.OwnerTeacherId == owner);
        }

        var rows = from m in modules
                   join u in db.Users on m.OwnerTeacherId equals u.Id
                   join s in db.Semesters on m.SemesterId equals s.Id
                   select new { Module = m, Owner = u, SemesterName = s.Name };
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.Module.SubjectName.Contains(term) || r.Module.Code.Contains(term)
                || r.Owner.FullName.Contains(term));
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await rows.OrderBy(r => r.Module.SubjectName).ThenBy(r => r.Module.Code)
            .Skip(paging.Skip).Take(paging.SafePageSize)
            .Select(r => new AdminModuleDto(r.Module.Id, r.Module.SubjectName, r.Module.Code, r.Module.IsArchived,
                r.Module.OwnerTeacherId, r.Owner.FullName, r.Owner.UserName!, r.SemesterName, r.Module.CreatedAt))
            .ToListAsync(cancellationToken);
        return new PagedResult<AdminModuleDto>(items, paging.SafePage, paging.SafePageSize, total);
    }

    public async Task<Result> TransferAsync(Guid moduleId, TransferModuleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await db.Modules.IgnoreQueryFilters([QueryFilters.SoftDelete])
            .SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        if (module is null)
        {
            return Error.NotFound("MODULE_NOT_FOUND");
        }

        var teacherOk = await (from u in db.Users
                               join ur in db.UserRoles on u.Id equals ur.UserId
                               where u.Id == request.NewTeacherId && u.IsActive && ur.RoleId == RoleSeed.TeacherId
                               select u.Id).AnyAsync(cancellationToken);
        if (!teacherOk)
        {
            return Error.Validation("TEACHER_NOT_FOUND", [new FieldError("newTeacherId", "TEACHER_NOT_FOUND")]);
        }

        var previous = module.OwnerTeacherId;
        if (previous == request.NewTeacherId)
        {
            return Result.Success();
        }

        module.TransferOwnership(request.NewTeacherId);
        audit.Add(AuditActions.ModuleOwnershipTransferred, "Module", moduleId.ToString(),
            new { from = previous, to = request.NewTeacherId, reason = request.Reason.Trim() });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
