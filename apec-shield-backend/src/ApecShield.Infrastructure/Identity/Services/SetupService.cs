using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Setup;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Identity.Services;

/// <summary>
/// Creates the single Admin from <c>Bootstrap:AdminSecret</c>. Once an Admin exists the operation
/// reports NotFound, and the filtered unique index <c>UX_UserRoles_SingleAdmin</c> makes a second Admin
/// impossible even under concurrent requests.
/// </summary>
internal sealed class SetupService(
    ApecShieldDbContext db,
    UserManager<AppUser> users,
    IOptions<BootstrapOptions> bootstrap,
    IAuditLogger audit) : ISetupService
{
    public async Task<bool> IsSetupRequiredAsync(CancellationToken cancellationToken) =>
        !await db.UserRoles.AnyAsync(r => r.RoleId == RoleSeed.AdminId, cancellationToken);

    public async Task<Result> CreateAdminAsync(SetupAdminRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsSetupRequiredAsync(cancellationToken))
        {
            return Error.NotFound();
        }

        var secret = bootstrap.Value.AdminSecret;
        if (string.IsNullOrEmpty(secret))
        {
            return Error.Forbidden("BOOTSTRAP_NOT_CONFIGURED");
        }

        // Compare hashes: equal length, constant time.
        if (!TokenHashing.FixedTimeEquals(TokenHashing.Sha256Hex(secret), TokenHashing.Sha256Hex(request.BootstrapSecret)))
        {
            await audit.WriteAsync(AuditActions.AdminBootstrapped, "User", null, new { success = false },
                cancellationToken: cancellationToken);
            return Error.Forbidden("BOOTSTRAP_SECRET_INVALID");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var admin = new AppUser
            {
                UserName = request.UserName.Trim().ToLowerInvariant(),
                FullName = request.FullName.Trim(),
                PreferredLanguage = LanguageCodes.ToContentLanguage(request.PreferredLanguage),
                MustChangePassword = false, // chosen by the admin; MFA enrollment is forced at first login
            };

            var created = await users.CreateAsync(admin, request.Password);
            if (!created.Succeeded)
            {
                return Result.Failure(Error.Validation("PASSWORD_REJECTED", created.Errors
                    .Select(e => new FieldError(e.Code.Contains("UserName", StringComparison.Ordinal) ? "userName" : "password",
                        IdentitySetup.MapErrorCode(e.Code))).ToList()));
            }

            try
            {
                var role = await users.AddToRoleAsync(admin, Roles.Admin);
                if (!role.Succeeded)
                {
                    return Result.Failure(Error.NotFound());
                }
            }
            catch (DbUpdateException)
            {
                return Result.Failure(Error.NotFound()); // another request created the admin first
            }

            audit.Add(AuditActions.AdminBootstrapped, "User", admin.Id.ToString(), new { success = true }, admin.Id);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        });
    }
}
