using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Bank;
using ApecShield.Domain.Bank;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Bank;

internal sealed class BankCategoryService(ApecShieldDbContext db, IBankAccessPolicy access, IAuditLogger audit) : IBankCategoryService
{
    public const string NotFoundCode = "BANK_CATEGORY_NOT_FOUND";
    public const string NotEmptyCode = "BANK_CATEGORY_NOT_EMPTY";
    public const string TeacherNotFoundCode = "TEACHER_NOT_FOUND";
    private const int MaxTeacherResults = 50;

    private static readonly Error NotFound = Error.NotFound(NotFoundCode);

    public async Task<IReadOnlyList<BankCategoryDto>> ListAsync(CancellationToken cancellationToken)
    {
        var teacherId = access.TeacherId;
        var rows = await (from c in access.ReadableCategories()
                          join owner in db.Users on c.OwnerTeacherId equals owner.Id
                          orderby c.Path
                          select new
                          {
                              Category = c,
                              OwnerName = owner.FullName,
                              Count = db.BankQuestions.Count(q => q.CategoryId == c.Id && !q.IsArchived),
                          }).AsNoTracking().ToListAsync(cancellationToken);

        var shares = await db.BankShares.AsNoTracking().Where(s => s.TeacherId == teacherId).ToListAsync(cancellationToken);
        var visible = rows.Select(r => r.Category.Id).ToHashSet();
        return rows.ConvertAll(r =>
        {
            var mine = r.Category.OwnerTeacherId == teacherId;
            var role = mine ? (BankShareRole?)null : RoleFor(r.Category, shares);

            // A shared subtree appears as a root for the grantee (its real parent is not visible).
            var parent = r.Category.ParentId is { } p && visible.Contains(p) ? p : (Guid?)null;
            return new BankCategoryDto(r.Category.Id, parent, r.Category.Name, r.Category.Depth, mine, role,
                mine ? null : r.OwnerName, r.Count, RowVersions.Encode(r.Category.RowVersion));
        });
    }

    public async Task<Result<BankCategoryDto>> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        QuestionBankCategory? parent = null;
        if (request.ParentId is { } parentId)
        {
            parent = await access.OwnedCategories().SingleOrDefaultAsync(c => c.Id == parentId, cancellationToken);
            if (parent is null)
            {
                return Error.Validation(NotFoundCode, [new FieldError("parentId", NotFoundCode)]);
            }
        }

        if (await NameTakenAsync(request.ParentId, request.Name, null, cancellationToken))
        {
            return Error.Conflict("BANK_CATEGORY_NAME_TAKEN");
        }

        var category = QuestionBankCategory.Create(access.TeacherId, request.Name, parent);
        db.QuestionBankCategories.Add(category);
        audit.Add(AuditActions.BankCategoryCreated, "BankCategory", category.Id.ToString(), new { parentId = request.ParentId });
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(category.Id, cancellationToken);
    }

    public async Task<Result<BankCategoryDto>> RenameAsync(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await access.OwnedCategories().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound;
        }

        if (RowVersions.Expect(db.Entry(category), request.RowVersion) is { } versionError)
        {
            return versionError;
        }

        if (await NameTakenAsync(category.ParentId, request.Name, id, cancellationToken))
        {
            return Error.Conflict("BANK_CATEGORY_NAME_TAKEN");
        }

        category.Rename(request.Name);
        audit.Add(AuditActions.BankCategoryChanged, "BankCategory", id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    /// <summary>Moves the subtree: paths of all descendants and of shares inside it are rebased in one transaction.</summary>
    public async Task<Result<BankCategoryDto>> MoveAsync(Guid id, MoveCategoryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await access.OwnedCategories().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound;
        }

        QuestionBankCategory? parent = null;
        if (request.ParentId is { } parentId
            && (parent = await access.OwnedCategories().SingleOrDefaultAsync(c => c.Id == parentId, cancellationToken)) is null)
        {
            return Error.Validation(NotFoundCode, [new FieldError("parentId", NotFoundCode)]);
        }

        if (await NameTakenAsync(request.ParentId, category.Name, id, cancellationToken))
        {
            return Error.Conflict("BANK_CATEGORY_NAME_TAKEN");
        }

        var oldPath = category.Path;
        var descendants = await access.OwnedCategories()
            .Where(c => c.Path.StartsWith(oldPath) && c.Id != id).ToListAsync(cancellationToken);
        var height = descendants.Count == 0 ? 0 : descendants.Max(d => d.Depth) - category.Depth;
        var oldDepth = category.Depth;
        category.MoveUnder(parent, height);

        foreach (var descendant in descendants)
        {
            descendant.Rebase(oldPath, category.Path, category.Depth - oldDepth);
        }

        var shares = await db.BankShares.Where(s => s.OwnerTeacherId == category.OwnerTeacherId && s.CategoryPath.StartsWith(oldPath))
            .ToListAsync(cancellationToken);
        shares.ForEach(s => s.Rebase(oldPath, category.Path));

        audit.Add(AuditActions.BankCategoryMoved, "BankCategory", id.ToString(), new { parentId = request.ParentId });
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var category = await access.OwnedCategories().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
        {
            return Result.Failure(NotFound);
        }

        // Questions are never deleted (tests and attempts reference their versions), so a category with any
        // question, archived or not, stays. Draw rules of other teachers' tests count too (checked as System by the FK).
        var inUse = await db.QuestionBankCategories.AnyAsync(c => c.ParentId == id, cancellationToken)
            || await db.BankQuestions.AnyAsync(q => q.CategoryId == id, cancellationToken)
            || await db.TestDrawRules.AnyAsync(r => r.CategoryId == id, cancellationToken);
        if (inUse)
        {
            return Result.Failure(Error.Conflict(NotEmptyCode, "Only empty categories that no draw rule uses can be deleted."));
        }

        db.QuestionBankCategories.Remove(category);
        audit.Add(AuditActions.BankCategoryDeleted, "BankCategory", id.ToString());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsForeignKeyViolation(ex))
        {
            db.ChangeTracker.Clear();
            return Result.Failure(Error.Conflict(NotEmptyCode, "Another teacher's draw rule uses this category."));
        }

        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<BankShareDto>>> SharesAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await access.OwnedCategories().AnyAsync(c => c.Id == id, cancellationToken))
        {
            return NotFound;
        }

        return await (from s in db.BankShares
                      join u in db.Users on s.TeacherId equals u.Id
                      where s.CategoryId == id
                      orderby u.FullName
                      select new BankShareDto(s.Id, s.CategoryId, s.TeacherId, u.FullName, s.Role))
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<BankShareDto>> ShareAsync(Guid id, ShareCategoryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await access.OwnedCategories().SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound;
        }

        var teacher = await ActiveTeachers().Where(u => u.Id == request.TeacherId)
            .Select(u => new { u.Id, u.FullName }).SingleOrDefaultAsync(cancellationToken);
        if (teacher is null || teacher.Id == category.OwnerTeacherId)
        {
            return Error.Validation(TeacherNotFoundCode, [new FieldError("teacherId", TeacherNotFoundCode)]);
        }

        var share = await db.BankShares.SingleOrDefaultAsync(s => s.CategoryId == id && s.TeacherId == teacher.Id, cancellationToken);
        if (share is null)
        {
            share = BankShare.Create(category, teacher.Id, request.Role);
            db.BankShares.Add(share);
        }
        else
        {
            share.ChangeRole(request.Role);
        }

        audit.Add(AuditActions.BankShared, "BankCategory", id.ToString(), new { teacherId = teacher.Id, role = request.Role });
        await db.SaveChangesAsync(cancellationToken);
        return new BankShareDto(share.Id, id, teacher.Id, teacher.FullName, share.Role);
    }

    public async Task<Result> UnshareAsync(Guid id, Guid teacherId, CancellationToken cancellationToken)
    {
        if (!await access.OwnedCategories().AnyAsync(c => c.Id == id, cancellationToken))
        {
            return Result.Failure(NotFound);
        }

        var share = await db.BankShares.SingleOrDefaultAsync(s => s.CategoryId == id && s.TeacherId == teacherId, cancellationToken);
        if (share is null)
        {
            return Result.Failure(Error.NotFound("BANK_SHARE_NOT_FOUND"));
        }

        db.BankShares.Remove(share);
        audit.Add(AuditActions.BankUnshared, "BankCategory", id.ToString(), new { teacherId });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<IReadOnlyList<TeacherLookupDto>> TeachersAsync(string? search, CancellationToken cancellationToken)
    {
        var me = access.TeacherId;
        var teachers = ActiveTeachers().Where(u => u.Id != me);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            teachers = teachers.Where(u => u.FullName.Contains(term) || u.UserName!.Contains(term));
        }

        return await teachers.OrderBy(u => u.FullName).Take(MaxTeacherResults)
            .Select(u => new TeacherLookupDto(u.Id, u.FullName)).ToListAsync(cancellationToken);
    }

    private static BankShareRole RoleFor(QuestionBankCategory category, List<BankShare> shares) =>
        shares.Where(s => s.OwnerTeacherId == category.OwnerTeacherId && category.Path.StartsWith(s.CategoryPath, StringComparison.Ordinal))
            .Select(s => s.Role).DefaultIfEmpty(BankShareRole.Viewer).Max();

    private IQueryable<AppUser> ActiveTeachers() =>
        db.Users.Where(u => u.IsActive && db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == RoleSeed.TeacherId));

    private Task<bool> NameTakenAsync(Guid? parentId, string name, Guid? except, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim();
        return access.OwnedCategories()
            .AnyAsync(c => c.ParentId == parentId && c.Name == trimmed && c.Id != except, cancellationToken);
    }

    private async Task<Result<BankCategoryDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var all = await ListAsync(cancellationToken);
        return all.FirstOrDefault(c => c.Id == id) is { } dto ? dto : NotFound;
    }
}
