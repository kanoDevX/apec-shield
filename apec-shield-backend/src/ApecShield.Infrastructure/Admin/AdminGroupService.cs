using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Admin.Groups;
using ApecShield.Domain.Groups;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

internal sealed class AdminGroupService(ApecShieldDbContext db, IAuditLogger audit) : IAdminGroupService
{
    private const string Entity = "StudentGroup";

    public async Task<IReadOnlyList<GroupDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken) =>
        await db.StudentGroups.AsNoTracking()
            .Where(g => includeArchived || !g.IsArchived)
            .OrderBy(g => g.Name)
            .Select(g => new GroupDto(g.Id, g.Name, g.AdmissionYear, g.IsArchived, g.Members.Count))
            .ToListAsync(cancellationToken);

    public async Task<Result<GroupDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var group = await db.StudentGroups.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new GroupDto(g.Id, g.Name, g.AdmissionYear, g.IsArchived, g.Members.Count))
            .SingleOrDefaultAsync(cancellationToken);
        if (group is null)
        {
            return Error.NotFound("GROUP_NOT_FOUND");
        }

        var members = await (from m in db.Set<StudentGroupMember>()
                             join u in db.Users on m.StudentId equals u.Id
                             where m.GroupId == id
                             orderby u.FullName
                             select new GroupMemberDto(u.Id, u.UserName!, u.FullName)).ToListAsync(cancellationToken);
        return new GroupDetailsDto(group, members);
    }

    public async Task<Result<GroupDto>> CreateAsync(SaveGroupRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await NameTakenAsync(request.Name, null, cancellationToken))
        {
            return Error.Conflict("GROUP_NAME_TAKEN");
        }

        var group = StudentGroup.Create(request.Name, request.AdmissionYear);
        db.StudentGroups.Add(group);
        audit.Add(AuditActions.GroupCreated, Entity, group.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return new GroupDto(group.Id, group.Name, group.AdmissionYear, group.IsArchived, 0);
    }

    public async Task<Result<GroupDto>> UpdateAsync(Guid id, SaveGroupRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var group = await LoadAsync(id, cancellationToken);
        if (group is null)
        {
            return Error.NotFound("GROUP_NOT_FOUND");
        }

        if (await NameTakenAsync(request.Name, id, cancellationToken))
        {
            return Error.Conflict("GROUP_NAME_TAKEN");
        }

        group.Rename(request.Name);
        audit.Add(AuditActions.GroupUpdated, Entity, id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(group);
    }

    public async Task<Result> ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var group = await LoadAsync(id, cancellationToken);
        if (group is null)
        {
            return Error.NotFound("GROUP_NOT_FOUND");
        }

        group.Archive();
        audit.Add(AuditActions.GroupArchived, Entity, id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<GroupDto>> AddMembersAsync(Guid id, GroupMembersRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var group = await LoadAsync(id, cancellationToken);
        if (group is null)
        {
            return Error.NotFound("GROUP_NOT_FOUND");
        }

        var ids = request.StudentIds.Distinct().ToList();
        var students = await (from ur in db.UserRoles
                              where ids.Contains(ur.UserId) && ur.RoleId == RoleSeed.StudentId
                              select ur.UserId).ToListAsync(cancellationToken);
        if (students.Count != ids.Count)
        {
            return Error.Validation("NOT_ALL_STUDENTS", [new FieldError("studentIds", "NOT_ALL_STUDENTS")]);
        }

        // A student belongs to one group: release other memberships first.
        var others = await db.StudentGroups.Include(g => g.Members)
            .Where(g => g.Id != id && g.Members.Any(m => ids.Contains(m.StudentId))).ToListAsync(cancellationToken);
        foreach (var other in others)
        {
            ids.ForEach(other.RemoveMember);
        }

        await db.SaveChangesAsync(cancellationToken);
        ids.ForEach(group.AddMember);
        audit.Add(AuditActions.GroupMembersChanged, Entity, id.ToString(), new { added = ids.Count });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(group);
    }

    public async Task<Result<GroupDto>> RemoveMembersAsync(Guid id, GroupMembersRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var group = await LoadAsync(id, cancellationToken);
        if (group is null)
        {
            return Error.NotFound("GROUP_NOT_FOUND");
        }

        foreach (var studentId in request.StudentIds)
        {
            group.RemoveMember(studentId);
        }

        audit.Add(AuditActions.GroupMembersChanged, Entity, id.ToString(), new { removed = request.StudentIds.Count });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(group);
    }

    private Task<StudentGroup?> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        db.StudentGroups.Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == id, cancellationToken);

    private Task<bool> NameTakenAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim();
        return db.StudentGroups.AnyAsync(g => g.Name == trimmed && g.Id != exceptId, cancellationToken);
    }

    private static GroupDto ToDto(StudentGroup g) => new(g.Id, g.Name, g.AdmissionYear, g.IsArchived, g.Members.Count);
}
