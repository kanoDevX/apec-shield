using ApecShield.Application.Features.Modules;
using ApecShield.Domain.Groups;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

/// <summary>
/// Active students and groups, for teachers composing access lists, and active teachers for co-teacher picking.
/// Read-only; at most 50 matches.
/// </summary>
internal sealed class StudentDirectory(ApecShieldDbContext db) : IStudentDirectory
{
    public const int MaxResults = 50;

    public async Task<IReadOnlyList<StudentLookupDto>> LookupAsync(string? search, Guid? groupId, CancellationToken cancellationToken)
    {
        var rows = from u in db.Users
                   join ur in db.UserRoles on u.Id equals ur.UserId
                   join gm in db.Set<StudentGroupMember>() on u.Id equals gm.StudentId into memberships
                   from gm in memberships.DefaultIfEmpty()
                   join g in db.StudentGroups on gm.GroupId equals g.Id into groups
                   from g in groups.DefaultIfEmpty()
                   where ur.RoleId == RoleSeed.StudentId && u.IsActive
                   select new { u, g };

        if (groupId is { } group)
        {
            rows = rows.Where(r => r.g != null && r.g.Id == group);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rows = rows.Where(r => r.u.FullName.Contains(term) || r.u.UserName!.Contains(term));
        }

        return await rows.OrderBy(r => r.u.FullName).Take(MaxResults)
            .Select(r => new StudentLookupDto(r.u.Id, r.u.FullName, r.u.UserName!,
                r.g == null ? null : r.g.Id, r.g == null ? null : r.g.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TeacherLookupDto>> LookupTeachersAsync(string? search, CancellationToken cancellationToken)
    {
        var rows = from u in db.Users
                   join ur in db.UserRoles on u.Id equals ur.UserId
                   where ur.RoleId == RoleSeed.TeacherId && u.IsActive
                   select u;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rows = rows.Where(u => u.FullName.Contains(term) || u.UserName!.Contains(term));
        }

        return await rows.OrderBy(u => u.FullName).Take(MaxResults)
            .Select(u => new TeacherLookupDto(u.Id, u.FullName, u.UserName!))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TeacherGroupDto>> GroupsAsync(CancellationToken cancellationToken) =>
        await db.StudentGroups.Where(g => !g.IsArchived).OrderBy(g => g.Name)
            .Select(g => new TeacherGroupDto(g.Id, g.Name, g.AdmissionYear, g.Members.Count))
            .ToListAsync(cancellationToken);
}
