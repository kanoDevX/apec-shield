using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Access;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Access;

/// <summary>
/// <see cref="IModuleAccessPolicy"/> over the database. Roles are cached for the request, so an endpoint check and the
/// service behind it cost one query. Lookups run under the caller's row-level security, so a module the caller has
/// no role in is invisible (<see cref="ModuleAccessDecision.NotFound"/>), never "forbidden".
/// </summary>
internal sealed class ModuleAccessPolicy(ApecShieldDbContext db, ICurrentUser currentUser) : IModuleAccessPolicy
{
    private readonly Dictionary<Guid, ModuleRole?> _roles = [];

    public async Task<ModuleRole?> RoleAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        if (_roles.TryGetValue(moduleId, out var cached))
        {
            return cached;
        }

        var teacherId = currentUser.RequiredUserId();
        var row = await db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
            .Where(m => m.Id == moduleId)
            .Select(m => new
            {
                m.OwnerTeacherId,
                Role = db.ModuleCollaborators.Where(c => c.ModuleId == m.Id && c.TeacherId == teacherId)
                    .Select(c => (ModuleRole?)c.Role).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        ModuleRole? role = null;
        if (row is not null)
        {
            role = row.OwnerTeacherId == teacherId ? ModuleRole.Owner : row.Role;
        }

        _roles[moduleId] = role;
        return role;
    }

    public async Task<bool> CanAsync(Guid moduleId, ModulePermission permission, CancellationToken cancellationToken) =>
        await RoleAsync(moduleId, cancellationToken) is { } role && ModulePermissions.Allows(role, permission);

    public async Task<ModuleAccessDecision> CheckAsync(ModuleResource resource, Guid id, ModulePermission permission,
        CancellationToken cancellationToken)
    {
        var moduleId = await ModuleOfAsync(resource, id, cancellationToken);
        if (moduleId is null || await RoleAsync(moduleId.Value, cancellationToken) is not { } role)
        {
            return ModuleAccessDecision.NotFound;
        }

        return ModulePermissions.Allows(role, permission) ? ModuleAccessDecision.Allowed : ModuleAccessDecision.Forbidden;
    }

    private Task<Guid?> ModuleOfAsync(ModuleResource resource, Guid id, CancellationToken cancellationToken)
    {
        var tests = db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly);
        IQueryable<Guid> query = resource switch
        {
            ModuleResource.Module => db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).Where(m => m.Id == id).Select(m => m.Id),
            ModuleResource.Test => tests.Where(t => t.Id == id).Select(t => t.ModuleId),
            ModuleResource.Attempt => db.Attempts.Where(a => a.Id == id)
                .Join(tests, a => a.TestId, t => t.Id, (_, t) => t.ModuleId),
            ModuleResource.Appeal => db.Appeals.Where(a => a.Id == id)
                .Join(tests, a => a.TestId, t => t.Id, (_, t) => t.ModuleId),
            ModuleResource.Document => db.IssuedDocuments.Where(d => d.Id == id).Select(d => d.ModuleId),
            _ => throw new ArgumentOutOfRangeException(nameof(resource), resource, "Unknown module resource."),
        };
        return query.Select(m => (Guid?)m).FirstOrDefaultAsync(cancellationToken);
    }
}
