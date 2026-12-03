using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Admin.Modules;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

internal sealed class ModuleTransferService(ApecShieldDbContext db, IAuditLogger audit) : IModuleTransferService
{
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
