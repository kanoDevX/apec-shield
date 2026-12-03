using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Modules;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Groups;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

internal sealed class ModuleService(
    ApecShieldDbContext db,
    ICurrentUser currentUser,
    TimeProvider time,
    IAuditLogger audit) : IModuleService
{
    public const string NotFoundCode = "MODULE_NOT_FOUND";

    private static readonly Error NotFound = Error.NotFound(NotFoundCode);

    public async Task<PagedResult<ModuleDto>> ListAsync(ModuleListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var paging = new PageRequest(query.Page, query.PageSize);
        var modules = Owned(query.IncludeArchived == true);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            modules = modules.Where(m => m.SubjectName.Contains(term) || m.Code.Contains(term));
        }

        var total = await modules.CountAsync(cancellationToken);
        var rows = await Project(modules.OrderBy(m => m.IsArchived).ThenBy(m => m.SubjectName).ThenBy(m => m.Code)
            .Skip(paging.Skip).Take(paging.SafePageSize)).ToListAsync(cancellationToken);
        return new PagedResult<ModuleDto>(rows, paging.SafePage, paging.SafePageSize, total);
    }

    public async Task<Result<ModuleDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var dto = await Project(Owned(includeArchived: true).Where(m => m.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return dto is null ? NotFound : dto;
    }

    public async Task<Result<ModuleDto>> CreateAsync(SaveModuleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = Module.Create(currentUser.RequiredUserId(), request.SubjectName, request.Code, request.Description);
        db.Modules.Add(module);
        audit.Add(AuditActions.ModuleCreated, "Module", module.Id.ToString(), new { module.Code });
        return await SaveAndGetAsync(module.Id, cancellationToken);
    }

    public async Task<Result<ModuleDto>> UpdateAsync(Guid id, SaveModuleRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await Owned(includeArchived: true).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (module is null)
        {
            return NotFound;
        }

        if (RowVersions.Expect(db.Entry(module), request.RowVersion) is { } versionError)
        {
            return versionError;
        }

        module.UpdateDetails(request.SubjectName, request.Code, request.Description);
        return await SaveAndGetAsync(module.Id, cancellationToken);
    }

    public async Task<Result<ModuleDeletionResponse>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var module = await Owned(includeArchived: true).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (module is null)
        {
            return NotFound;
        }

        var hasTests = await db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .AnyAsync(t => t.ModuleId == id, cancellationToken);
        ModuleDeletion outcome;
        if (hasTests)
        {
            module.Archive(); // results and attempts must stay available
            outcome = ModuleDeletion.Archived;
        }
        else
        {
            db.Modules.Remove(module);
            outcome = ModuleDeletion.Deleted;
        }

        audit.Add(hasTests ? AuditActions.ModuleArchived : AuditActions.ModuleDeleted, "Module", id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return new ModuleDeletionResponse(outcome);
    }

    public async Task<Result<ModuleDto>> RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        var module = await Owned(includeArchived: true).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (module is null)
        {
            return NotFound;
        }

        module.Restore();
        return await SaveAndGetAsync(id, cancellationToken);
    }

    public async Task<Result<PagedResult<ModuleStudentDto>>> ListStudentsAsync(Guid id, ModuleStudentQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!await Owned(includeArchived: true).AnyAsync(m => m.Id == id, cancellationToken))
        {
            return NotFound;
        }

        var paging = new PageRequest(query.Page, query.PageSize);
        var rows = from s in db.ModuleStudents
                   join u in db.Users on s.StudentId equals u.Id
                   join gm in db.Set<StudentGroupMember>() on u.Id equals gm.StudentId into memberships
                   from gm in memberships.DefaultIfEmpty()
                   join g in db.StudentGroups on gm.GroupId equals g.Id into groups
                   from g in groups.DefaultIfEmpty()
                   where s.ModuleId == id
                   select new { s, u, GroupName = g == null ? null : g.Name };

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.u.FullName.Contains(term) || r.u.UserName!.Contains(term));
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await rows.OrderBy(r => r.u.FullName).Skip(paging.Skip).Take(paging.SafePageSize)
            .Select(r => new ModuleStudentDto(r.u.Id, r.u.FullName, r.u.UserName!, r.GroupName, r.s.AssignedAt, r.s.SourceGroupId))
            .ToListAsync(cancellationToken);
        return new PagedResult<ModuleStudentDto>(items, paging.SafePage, paging.SafePageSize, total);
    }

    public async Task<Result<AssignmentResultDto>> AssignStudentsAsync(Guid id, AssignStudentsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await LoadWithStudentsAsync(id, cancellationToken);
        if (module is null)
        {
            return NotFound;
        }

        var requested = request.StudentIds.Distinct().ToList();
        var students = await ActiveStudentIdsAsync(requested, cancellationToken);
        if (students.Count != requested.Count)
        {
            return Error.Validation("STUDENTS_NOT_FOUND", [new FieldError("studentIds", "STUDENTS_NOT_FOUND")]);
        }

        var result = Assign(module, students, sourceGroupId: null);
        audit.Add(AuditActions.ModuleStudentsAssigned, "Module", id.ToString(), new { added = result.Added });
        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task<Result<AssignmentResultDto>> AddGroupAsync(Guid id, GroupAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await LoadWithStudentsAsync(id, cancellationToken);
        if (module is null)
        {
            return NotFound;
        }

        if (await GroupMembersAsync(request.GroupId, cancellationToken) is not { } members)
        {
            return Error.Validation("GROUP_NOT_FOUND", [new FieldError("groupId", "GROUP_NOT_FOUND")]);
        }

        var result = Assign(module, members, request.GroupId);
        audit.Add(AuditActions.ModuleStudentsAssigned, "Module", id.ToString(), new { group = request.GroupId, added = result.Added });
        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task<Result<GroupSyncResultDto>> SyncGroupAsync(Guid id, GroupAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = await LoadWithStudentsAsync(id, cancellationToken);
        if (module is null)
        {
            return NotFound;
        }

        if (await GroupMembersAsync(request.GroupId, cancellationToken) is not { } members)
        {
            return Error.Validation("GROUP_NOT_FOUND", [new FieldError("groupId", "GROUP_NOT_FOUND")]);
        }

        var now = time.GetUtcNow();
        var assignedBy = currentUser.RequiredUserId();
        var added = members.Where(s => module.AssignStudent(s, assignedBy, now, request.GroupId)).ToList();

        var removed = new List<Guid>();
        var kept = new List<Guid>();
        if (request.RemoveDeparted)
        {
            var current = members.ToHashSet();
            var departed = module.Students.Where(s => s.SourceGroupId == request.GroupId && !current.Contains(s.StudentId))
                .Select(s => s.StudentId).ToList();
            var busy = await StudentsWithActiveAttemptAsync(id, departed, cancellationToken);
            foreach (var studentId in departed)
            {
                if (busy.Contains(studentId))
                {
                    kept.Add(studentId);
                }
                else if (module.UnassignStudent(studentId))
                {
                    removed.Add(studentId);
                }
            }
        }

        audit.Add(AuditActions.ModuleGroupSynced, "Module", id.ToString(),
            new { group = request.GroupId, added = added.Count, removed = removed.Count, kept = kept.Count });
        await db.SaveChangesAsync(cancellationToken);
        return new GroupSyncResultDto(added, removed, kept);
    }

    public async Task<Result> RemoveStudentAsync(Guid id, Guid studentId, CancellationToken cancellationToken)
    {
        var module = await LoadWithStudentsAsync(id, cancellationToken);
        if (module is null)
        {
            return Result.Failure(NotFound);
        }

        if (!module.HasStudent(studentId))
        {
            return Result.Failure(Error.NotFound("STUDENT_NOT_ASSIGNED"));
        }

        if ((await StudentsWithActiveAttemptAsync(id, [studentId], cancellationToken)).Count > 0)
        {
            return Result.Failure(Error.Conflict("STUDENT_HAS_ACTIVE_ATTEMPT"));
        }

        module.UnassignStudent(studentId);
        audit.Add(AuditActions.ModuleStudentRemoved, "Module", id.ToString(), new { student = studentId });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Modules of the current teacher. Row-level security enforces the same rule in the database.</summary>
    private IQueryable<Module> Owned(bool includeArchived)
    {
        var teacherId = currentUser.RequiredUserId();
        var modules = includeArchived ? db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) : db.Modules;
        return modules.Where(m => m.OwnerTeacherId == teacherId);
    }

    private Task<Module?> LoadWithStudentsAsync(Guid id, CancellationToken cancellationToken) =>
        Owned(includeArchived: false).Include(m => m.Students).SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    private IQueryable<ModuleDto> Project(IQueryable<Module> modules)
    {
        var active = AttemptStatusRules.Active;
        return modules.Select(m => new ModuleDto(
            m.Id,
            m.SubjectName,
            m.Code,
            m.Description,
            m.IsArchived,
            db.Tests.Count(t => t.ModuleId == m.Id),
            db.ModuleStudents.Count(s => s.ModuleId == m.Id),
            db.Attempts.Count(a => active.Contains(a.Status)
                && db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).Any(t => t.Id == a.TestId && t.ModuleId == m.Id)),
            m.CreatedAt,
            Convert.ToBase64String(m.RowVersion)));
    }

    private async Task<Result<ModuleDto>> SaveAndGetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, ModuleConfiguration.UniqueCodeIndex))
        {
            return Error.Conflict("MODULE_CODE_TAKEN");
        }

        return await GetAsync(id, cancellationToken);
    }

    private AssignmentResultDto Assign(Module module, List<Guid> students, Guid? sourceGroupId)
    {
        var now = time.GetUtcNow();
        var assignedBy = currentUser.RequiredUserId();
        var added = students.Count(s => module.AssignStudent(s, assignedBy, now, sourceGroupId));
        return new AssignmentResultDto(added, students.Count - added);
    }

    private Task<List<Guid>> ActiveStudentIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        (from u in db.Users
         join ur in db.UserRoles on u.Id equals ur.UserId
         where ids.Contains(u.Id) && u.IsActive && ur.RoleId == RoleSeed.StudentId
         select u.Id).ToListAsync(cancellationToken);

    /// <summary>Active student members of a non-archived group, or <c>null</c> when the group does not exist.</summary>
    private async Task<List<Guid>?> GroupMembersAsync(Guid groupId, CancellationToken cancellationToken)
    {
        if (!await db.StudentGroups.AnyAsync(g => g.Id == groupId && !g.IsArchived, cancellationToken))
        {
            return null;
        }

        return await (from gm in db.Set<StudentGroupMember>()
                      join u in db.Users on gm.StudentId equals u.Id
                      where gm.GroupId == groupId && u.IsActive
                      select u.Id).ToListAsync(cancellationToken);
    }

    private async Task<HashSet<Guid>> StudentsWithActiveAttemptAsync(Guid moduleId, List<Guid> students,
        CancellationToken cancellationToken)
    {
        if (students.Count == 0)
        {
            return [];
        }

        var active = AttemptStatusRules.Active;
        var busy = await (from a in db.Attempts
                          join t in db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) on a.TestId equals t.Id
                          where t.ModuleId == moduleId && students.Contains(a.StudentId) && active.Contains(a.Status)
                          select a.StudentId).Distinct().ToListAsync(cancellationToken);
        return [.. busy];
    }
}
