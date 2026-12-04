using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Overrides;
using ApecShield.Domain.Groups;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

/// <summary>
/// Per-student and per-group overrides of a teacher's own test (F09). The student must be assigned to the test's
/// module; the group must exist and not be archived. One override per student and per group.
/// </summary>
internal sealed class TestOverrideService(ApecShieldDbContext db, OwnedContent owned, IAuditLogger audit) : ITestOverrideService
{
    public const string NotFoundCode = "OVERRIDE_NOT_FOUND";
    public const string ExistsCode = "OVERRIDE_EXISTS";
    public const string StudentNotAssignedCode = "OVERRIDE_STUDENT_NOT_ASSIGNED";
    public const string GroupNotFoundCode = "OVERRIDE_GROUP_NOT_FOUND";
    private const string Entity = "TestOverride";

    public async Task<Result<IReadOnlyList<TestOverrideDto>>> ListAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (await OwnedTestAsync(testId, cancellationToken) is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var rows = await db.TestOverrides.AsNoTracking().Where(o => o.TestId == testId).OrderBy(o => o.CreatedAt)
            .ToListAsync(cancellationToken);
        return Result<IReadOnlyList<TestOverrideDto>>.Success(await ToDtosAsync(rows, cancellationToken));
    }

    public async Task<Result<TestOverrideDto>> CreateAsync(Guid testId, SaveTestOverrideRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await OwnedTestAsync(testId, cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        if (await CheckTargetAsync(test, request, cancellationToken) is { } error)
        {
            return error;
        }

        if (await db.TestOverrides.AnyAsync(o => o.TestId == testId
                && ((request.StudentId != null && o.StudentId == request.StudentId)
                    || (request.GroupId != null && o.GroupId == request.GroupId)), cancellationToken))
        {
            return Error.Conflict(ExistsCode);
        }

        var row = TestOverride.Create(testId, request.StudentId, request.GroupId, Terms(request), owned.TeacherId);
        db.TestOverrides.Add(row);
        audit.Add(AuditActions.TestOverrideCreated, Entity, row.Id.ToString(), Audit(row));
        await db.SaveChangesAsync(cancellationToken);
        return (await ToDtosAsync([row], cancellationToken))[0];
    }

    public async Task<Result<TestOverrideDto>> UpdateAsync(Guid testId, Guid overrideId, SaveTestOverrideRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await OwnedOverrideAsync(testId, overrideId, cancellationToken);
        if (row is null)
        {
            return Error.NotFound(NotFoundCode);
        }

        if (row.StudentId != request.StudentId || row.GroupId != request.GroupId)
        {
            return Error.Validation(TestOverride.TargetInvalidCode, [new FieldError("studentId", TestOverride.TargetInvalidCode)],
                "The target of an override cannot change; delete it and create another.");
        }

        row.Update(Terms(request), owned.TeacherId);
        audit.Add(AuditActions.TestOverrideUpdated, Entity, row.Id.ToString(), Audit(row));
        await db.SaveChangesAsync(cancellationToken);
        return (await ToDtosAsync([row], cancellationToken))[0];
    }

    public async Task<Result> DeleteAsync(Guid testId, Guid overrideId, CancellationToken cancellationToken)
    {
        var row = await OwnedOverrideAsync(testId, overrideId, cancellationToken);
        if (row is null)
        {
            return Error.NotFound(NotFoundCode);
        }

        db.TestOverrides.Remove(row);
        audit.Add(AuditActions.TestOverrideDeleted, Entity, row.Id.ToString(), new { row.TestId, row.StudentId, row.GroupId });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<StudentTermsDto>>> TermsAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await OwnedTestAsync(testId, cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var students = await (from ms in db.ModuleStudents
                              join u in db.Users on ms.StudentId equals u.Id
                              where ms.ModuleId == test.ModuleId
                              orderby u.FullName
                              select new { u.Id, u.FullName, UserName = u.UserName! }).ToListAsync(cancellationToken);
        var ids = students.Select(s => s.Id).ToList();
        var groups = await (from m in db.Set<StudentGroupMember>()
                            join g in db.StudentGroups on m.GroupId equals g.Id
                            where ids.Contains(m.StudentId) && !g.IsArchived
                            select new { m.StudentId, g.Id, g.Name }).ToListAsync(cancellationToken);
        var overrides = await db.TestOverrides.AsNoTracking().Where(o => o.TestId == testId).ToListAsync(cancellationToken);
        var accommodations = await db.StudentAccommodations.AsNoTracking().Where(a => ids.Contains(a.StudentId))
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);
        var rows = students.Select(s =>
        {
            var group = groups.Find(g => g.StudentId == s.Id);
            var terms = AttemptTerms.Resolve(test,
                overrides.Find(o => o.StudentId == s.Id),
                group is null ? null : overrides.Find(o => o.GroupId == group.Id),
                accommodations.GetValueOrDefault(s.Id));
            return new StudentTermsDto(s.Id, s.FullName, s.UserName, group?.Name, terms.AvailableFrom, terms.AvailableUntil,
                terms.DurationMinutes, terms.MaxAttempts, terms.TimeMultiplier, terms.AccommodationMinutes, terms.HasOverride,
                AttemptTerms.Label(terms.TimeMultiplier, terms.AccommodationMinutes, terms.HasOverride));
        }).ToList();
        return Result<IReadOnlyList<StudentTermsDto>>.Success(rows);
    }

    private Task<Test?> OwnedTestAsync(Guid testId, CancellationToken cancellationToken) =>
        owned.Tests().AsNoTracking().SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);

    private async Task<TestOverride?> OwnedOverrideAsync(Guid testId, Guid overrideId, CancellationToken cancellationToken) =>
        await OwnedTestAsync(testId, cancellationToken) is null
            ? null
            : await db.TestOverrides.SingleOrDefaultAsync(o => o.Id == overrideId && o.TestId == testId, cancellationToken);

    private async Task<Error?> CheckTargetAsync(Test test, SaveTestOverrideRequest request, CancellationToken cancellationToken)
    {
        if (request.StudentId is { } studentId
            && !await db.ModuleStudents.AnyAsync(ms => ms.ModuleId == test.ModuleId && ms.StudentId == studentId, cancellationToken))
        {
            return Error.Validation(StudentNotAssignedCode, [new FieldError("studentId", StudentNotAssignedCode)]);
        }

        if (request.GroupId is { } groupId
            && !await db.StudentGroups.AnyAsync(g => g.Id == groupId && !g.IsArchived, cancellationToken))
        {
            return Error.Validation(GroupNotFoundCode, [new FieldError("groupId", GroupNotFoundCode)]);
        }

        return null;
    }

    private static TestOverrideTerms Terms(SaveTestOverrideRequest request) =>
        new(request.Reason, request.AvailableFrom, request.AvailableUntil, request.DurationMinutes, request.ExtraAttempts);

    private static object Audit(TestOverride row) => new
    {
        row.TestId,
        row.StudentId,
        row.GroupId,
        row.AvailableFrom,
        row.AvailableUntil,
        row.DurationMinutes,
        row.ExtraAttempts,
        row.Reason,
    };

    private async Task<IReadOnlyList<TestOverrideDto>> ToDtosAsync(IReadOnlyList<TestOverride> rows, CancellationToken cancellationToken)
    {
        var studentIds = rows.Where(r => r.StudentId != null).Select(r => r.StudentId!.Value).ToList();
        var groupIds = rows.Where(r => r.GroupId != null).Select(r => r.GroupId!.Value).ToList();
        var names = await db.Users.AsNoTracking().Where(u => studentIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
        var groups = await db.StudentGroups.AsNoTracking().Where(g => groupIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Name, cancellationToken);
        return rows.Select(r => new TestOverrideDto(r.Id, r.StudentId,
            r.StudentId is { } s ? names.GetValueOrDefault(s) : null, r.GroupId,
            r.GroupId is { } g ? groups.GetValueOrDefault(g) : null,
            r.AvailableFrom, r.AvailableUntil, r.DurationMinutes, r.ExtraAttempts, r.Reason, r.CreatedAt)).ToList();
    }
}
