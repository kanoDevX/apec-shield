using ApecShield.Application.Common.Abstractions;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Access;

/// <summary>
/// Query building blocks for module permissions (F15): the modules in which the signed-in teacher holds a permission,
/// as the owner or as a collaborator whose role allows it. Row-level security (V5) applies the same rule in SQL Server.
/// </summary>
internal sealed class ModuleAccess(ApecShieldDbContext db, ICurrentUser currentUser)
{
    public Guid TeacherId => currentUser.RequiredUserId();

    public IQueryable<Module> Modules(ModulePermission permission = ModulePermission.View, bool includeArchived = true)
    {
        var teacherId = TeacherId;
        var roles = ModulePermissions.CollaboratorRolesWith(permission).ToList();
        var modules = includeArchived ? db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) : db.Modules;
        return roles.Count == 0
            ? modules.Where(m => m.OwnerTeacherId == teacherId)
            : modules.Where(m => m.OwnerTeacherId == teacherId
                || db.ModuleCollaborators.Any(c => c.ModuleId == m.Id && c.TeacherId == teacherId && roles.Contains(c.Role)));
    }
}
