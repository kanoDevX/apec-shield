using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Admin.Users;
using ApecShield.Domain.Groups;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Identity.Mfa;
using ApecShield.Infrastructure.Identity.Passwords;
using ApecShield.Infrastructure.Identity.Tokens;
using ApecShield.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

/// <summary>Teacher and student account management. The Admin account itself is protected from changes here.</summary>
internal sealed class AdminUserService(
    ApecShieldDbContext db,
    UserManager<AppUser> users,
    RefreshTokenService refreshTokens,
    MfaStore mfa,
    IAuditLogger audit,
    INotificationPublisher notifications,
    TimeProvider time) : IAdminUserService
{
    private const string Entity = "User";

    /// <summary>Audit record and the welcome notification (outbox) of a new account, saved with it.</summary>
    private void RecordCreated(Guid userId, string role)
    {
        audit.Add(AuditActions.UserCreated, Entity, userId.ToString(), new { role });
        notifications.Publish(new NotificationMessage(NotificationTypes.AccountCreated, [userId], NotificationPayload.Of(("role", role))));
    }

    public async Task<PagedResult<AdminUserDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var paging = new PageRequest(query.Page, query.PageSize);
        var rows = Project(time.GetUtcNow());

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            rows = rows.Where(r => r.Role == query.Role);
        }

        if (query.GroupId is { } groupId)
        {
            rows = rows.Where(r => r.GroupId == groupId);
        }

        if (query.IsActive is { } active)
        {
            rows = rows.Where(r => r.IsActive == active);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.FullName.Contains(term) || r.UserName.Contains(term));
        }

        if (query.IsLockedOut is { } locked)
        {
            rows = rows.Where(r => r.IsLockedOut == locked);
        }

        var total = await rows.CountAsync(cancellationToken);
        var items = await Sort(rows, query.Sort)
            .Skip(paging.Skip).Take(paging.SafePageSize).ToListAsync(cancellationToken);
        return new PagedResult<AdminUserDto>(items.ConvertAll(r => r.ToDto()), paging.SafePage, paging.SafePageSize, total);
    }

    private static IOrderedQueryable<UserRow> Sort(IQueryable<UserRow> rows, string? sort) => sort switch
    {
        "-name" => rows.OrderByDescending(r => r.FullName).ThenBy(r => r.UserName),
        "lastLogin" => rows.OrderBy(r => r.LastLoginAt).ThenBy(r => r.FullName),
        "-lastLogin" => rows.OrderByDescending(r => r.LastLoginAt).ThenBy(r => r.FullName),
        "created" => rows.OrderBy(r => r.CreatedAt).ThenBy(r => r.FullName),
        "-created" => rows.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.FullName),
        _ => rows.OrderBy(r => r.FullName).ThenBy(r => r.UserName),
    };

    public async Task<Result<AdminUserDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await Project(time.GetUtcNow()).SingleOrDefaultAsync(u => u.Id == id, cancellationToken);
        return row is null ? Error.NotFound("USER_NOT_FOUND") : row.ToDto();
    }

    public async Task<UserNameSuggestionResponse> SuggestUserNameAsync(string fullName, CancellationToken cancellationToken)
    {
        var taken = await TakenUserNamesAsync(fullName, cancellationToken);
        return new UserNameSuggestionResponse(UserNameSuggester.Suggest(fullName, taken.Contains));
    }

    public async Task<Result<CreatedUserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Role is not (Roles.Teacher or Roles.Student))
        {
            return Error.Validation("ROLE_NOT_ALLOWED", [new FieldError("role", "ROLE_NOT_ALLOWED")]);
        }

        StudentGroup? group = null;
        if (request.GroupId is { } groupId)
        {
            group = await db.StudentGroups.Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == groupId && !g.IsArchived, cancellationToken);
            if (group is null)
            {
                return Error.Validation("GROUP_NOT_FOUND", [new FieldError("groupId", "GROUP_NOT_FOUND")]);
            }
        }

        var userName = string.IsNullOrWhiteSpace(request.UserName)
            ? (await SuggestUserNameAsync(request.FullName, cancellationToken)).UserName
            : request.UserName.Trim().ToLowerInvariant();
        if (await users.FindByNameAsync(userName) is not null)
        {
            return Error.Conflict("USERNAME_TAKEN");
        }

        var password = TemporaryPasswords.Generate();
        var user = NewUser(request, userName);

        var strategy = db.Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                return Result.Failure(Error.Validation("USER_REJECTED",
                    created.Errors.Select(e => new FieldError("userName", IdentitySetup.MapErrorCode(e.Code))).ToList()));
            }

            await users.AddToRoleAsync(user, request.Role);
            group?.AddMember(user.Id);
            RecordCreated(user.Id, request.Role);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        });

        if (!result.IsSuccess)
        {
            return result.Error;
        }

        var dto = await GetAsync(user.Id, cancellationToken);
        return new CreatedUserResponse(dto.Value, password);
    }

    private static AppUser NewUser(CreateUserRequest request, string userName) => new()
    {
        UserName = userName,
        FullName = request.FullName.Trim(),
        PreferredLanguage = LanguageCodes.ToContentLanguage(request.PreferredLanguage),
        IsMinor = request.IsMinor,
        MustChangePassword = true,
    };

    public async Task<Result<AdminUserDto>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (user, role, error) = await FindManagedAsync(id);
        if (error is not null)
        {
            return error;
        }

        user!.FullName = request.FullName.Trim();
        user.PreferredLanguage = LanguageCodes.ToContentLanguage(request.PreferredLanguage);
        if (request.IsMinor is { } isMinor && isMinor != user.IsMinor)
        {
            if (!string.Equals(role, Roles.Student, StringComparison.Ordinal))
            {
                return Error.Validation("MINOR_ONLY_FOR_STUDENTS", [new FieldError("isMinor", "MINOR_ONLY_FOR_STUDENTS")]);
            }

            user.IsMinor = isMinor;
            if (user.BlockedByGuardianConsent)
            {
                // A student marked as a minor without a guardian consent on file must not stay signed in.
                await users.UpdateSecurityStampAsync(user);
                await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
            }
        }

        if (string.Equals(role, Roles.Student, StringComparison.Ordinal))
        {
            var groupError = await MoveToGroupAsync(user.Id, request.GroupId, cancellationToken);
            if (groupError is not null)
            {
                return groupError;
            }
        }
        else if (request.GroupId is not null)
        {
            return Error.Validation("GROUP_ONLY_FOR_STUDENTS", [new FieldError("groupId", "GROUP_ONLY_FOR_STUDENTS")]);
        }

        await users.UpdateAsync(user);
        audit.Add(AuditActions.UserUpdated, Entity, user.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var (user, _, error) = await FindManagedAsync(id);
        if (error is not null)
        {
            return error;
        }

        user!.IsActive = isActive;
        user.DeactivatedAt = isActive ? null : time.GetUtcNow();
        await users.UpdateAsync(user);
        if (!isActive)
        {
            await users.UpdateSecurityStampAsync(user);
            await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
        }

        audit.Add(isActive ? AuditActions.UserReactivated : AuditActions.UserDeactivated, Entity, user.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<ResetPasswordResponse>> ResetPasswordAsync(Guid id, CancellationToken cancellationToken)
    {
        var (user, _, error) = await FindManagedAsync(id);
        if (error is not null)
        {
            return error;
        }

        var password = TemporaryPasswords.Generate();
        await users.RemovePasswordAsync(user!);
        var added = await users.AddPasswordAsync(user!, password);
        if (!added.Succeeded)
        {
            return Error.Conflict("PASSWORD_RESET_FAILED");
        }

        user!.MustChangePassword = true;
        await users.UpdateAsync(user);
        await users.UpdateSecurityStampAsync(user);
        await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
        audit.Add(AuditActions.PasswordReset, Entity, user.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return new ResetPasswordResponse(password);
    }

    public async Task<Result> UnlockAsync(Guid id, CancellationToken cancellationToken)
    {
        var (user, _, error) = await FindManagedAsync(id);
        if (error is not null)
        {
            return error;
        }

        await users.SetLockoutEndDateAsync(user!, null);
        await users.ResetAccessFailedCountAsync(user!);
        audit.Add(AuditActions.UserUnlocked, Entity, user!.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result> ResetMfaAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (user, _, error) = await FindManagedAsync(id);
        if (error is not null)
        {
            return error;
        }

        await mfa.ClearAsync(user!);
        await users.UpdateSecurityStampAsync(user!);
        await refreshTokens.RevokeAllForUserAsync(user!.Id, cancellationToken);
        audit.Add(AuditActions.MfaReset, Entity, user.Id.ToString(), new { reason = request.Reason.Trim() });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Loads a teacher or student; the Admin account is never managed through these endpoints.</summary>
    private async Task<(AppUser? User, string? Role, Error? Error)> FindManagedAsync(Guid id)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return (null, null, Error.NotFound("USER_NOT_FOUND"));
        }

        var role = (await users.GetRolesAsync(user)).SingleOrDefault();
        return role is Roles.Teacher or Roles.Student
            ? (user, role, null)
            : (null, null, Error.Forbidden("ADMIN_ACCOUNT_PROTECTED"));
    }

    private async Task<Error?> MoveToGroupAsync(Guid studentId, Guid? groupId, CancellationToken cancellationToken)
    {
        var current = await db.StudentGroups.Include(g => g.Members)
            .Where(g => g.Members.Any(m => m.StudentId == studentId)).ToListAsync(cancellationToken);
        if (groupId is null)
        {
            current.ForEach(g => g.RemoveMember(studentId));
            return null;
        }

        if (current.Exists(g => g.Id == groupId))
        {
            return null;
        }

        var target = await db.StudentGroups.Include(g => g.Members)
            .SingleOrDefaultAsync(g => g.Id == groupId && !g.IsArchived, cancellationToken);
        if (target is null)
        {
            return Error.Validation("GROUP_NOT_FOUND", [new FieldError("groupId", "GROUP_NOT_FOUND")]);
        }

        current.ForEach(g => g.RemoveMember(studentId));
        await db.SaveChangesAsync(cancellationToken); // free the unique StudentId slot before re-inserting
        target.AddMember(studentId);
        return null;
    }

    private async Task<HashSet<string>> TakenUserNamesAsync(string fullName, CancellationToken cancellationToken)
    {
        var prefix = UserNameSuggester.Suggest(fullName, _ => false);
        var names = await db.Users.Where(u => u.UserName!.StartsWith(prefix)).Select(u => u.UserName!).ToListAsync(cancellationToken);
        return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }

    private IQueryable<UserRow> Project(DateTimeOffset now) =>
        from u in db.Users
        join ur in db.UserRoles on u.Id equals ur.UserId
        join r in db.Roles on ur.RoleId equals r.Id
        join m in db.Set<StudentGroupMember>() on u.Id equals m.StudentId into memberships
        from m in memberships.DefaultIfEmpty()
        join g in db.StudentGroups on m.GroupId equals g.Id into groups
        from g in groups.DefaultIfEmpty()
        select new UserRow
        {
            Id = u.Id,
            UserName = u.UserName!,
            FullName = u.FullName,
            Role = r.Name!,
            PreferredLanguage = u.PreferredLanguage,
            IsActive = u.IsActive,
            IsLockedOut = u.LockoutEnd != null && u.LockoutEnd > now,
            MfaEnabled = u.TwoFactorEnabled,
            MustChangePassword = u.MustChangePassword,
            GroupId = g == null ? null : g.Id,
            GroupName = g == null ? null : g.Name,
            CreatedAt = u.CreatedAt,
            LastLoginAt = u.LastLoginAt,
            IsMinor = u.IsMinor,
            GuardianConsentOnFile = u.GuardianConsentOnFile,
        };

    /// <summary>Flat projection; a class with init members so EF Core can filter and sort on it.</summary>
    private sealed class UserRow
    {
        public required Guid Id { get; init; }

        public required string UserName { get; init; }

        public required string FullName { get; init; }

        public required string Role { get; init; }

        public required Domain.Common.ContentLanguage PreferredLanguage { get; init; }

        public required bool IsActive { get; init; }

        public required bool IsLockedOut { get; init; }

        public required bool MfaEnabled { get; init; }

        public required bool MustChangePassword { get; init; }

        public Guid? GroupId { get; init; }

        public string? GroupName { get; init; }

        public required DateTimeOffset CreatedAt { get; init; }

        public DateTimeOffset? LastLoginAt { get; init; }

        public required bool IsMinor { get; init; }

        public required bool GuardianConsentOnFile { get; init; }

        public AdminUserDto ToDto() => new(Id, UserName, FullName, Role, LanguageCodes.FromContentLanguage(PreferredLanguage),
            IsActive, IsLockedOut, MfaEnabled, MustChangePassword, GroupId, GroupName, CreatedAt, LastLoginAt, IsMinor,
            GuardianConsentOnFile, IsActive && (!IsMinor || GuardianConsentOnFile));
    }
}
