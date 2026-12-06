using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Auth;
using ApecShield.Application.Features.Compliance;
using ApecShield.Infrastructure.Identity.Mfa;
using ApecShield.Infrastructure.Identity.Tokens;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Identity.Services;

/// <summary>
/// Login state machine: password → (MFA) → (password change) → (MFA enrollment for staff) → full session.
/// Every failure that could reveal whether an account exists returns <c>INVALID_CREDENTIALS</c>.
/// </summary>
internal sealed partial class AuthService(
    UserManager<AppUser> users,
    IPasswordHasher<AppUser> hasher,
    ApecShieldDbContext db,
    AccessTokenIssuer accessTokens,
    RefreshTokenService refreshTokens,
    MfaStore mfa,
    MfaTicketProtector mfaTickets,
    LoginThrottle throttle,
    IAuditLogger audit,
    IOptions<AuthOptions> authOptions,
    IOptions<CollegeOptions> college,
    TimeProvider time,
    ILogger<AuthService> logger) : IAuthService
{
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string MfaInvalid = "MFA_INVALID";
    public const string SessionInvalid = "SESSION_INVALID";

    // Hash of a random password, verified when the user does not exist so the timing matches a real check.
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<AppUser>(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions
        {
            IterationCount = IdentitySetup.PasswordIterations,
        })).HashPassword(new AppUser(), Guid.NewGuid().ToString("N")));

    public async Task<Result<AuthOutcome>> LoginAsync(LoginRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(client);

        var normalized = users.NormalizeName(request.UserName.Trim()) ?? string.Empty;
        if (!throttle.TryAcquire(client.PartitionKey, normalized))
        {
            return Error.TooManyRequests("LOGIN_RATE_LIMITED");
        }

        var user = await users.FindByNameAsync(request.UserName.Trim());
        if (user is null)
        {
            hasher.VerifyHashedPassword(new AppUser(), DummyHash.Value, request.Password);
            await audit.WriteAsync(AuditActions.LoginFailed, "User", null, new { reason = "unknown_user" },
                cancellationToken: cancellationToken);
            return Error.Unauthorized(InvalidCredentials);
        }

        if (!user.IsActive || await users.IsLockedOutAsync(user))
        {
            hasher.VerifyHashedPassword(user, DummyHash.Value, request.Password);
            await audit.WriteAsync(AuditActions.LoginFailed, "User", user.Id.ToString(),
                new { reason = user.IsActive ? "locked_out" : "inactive" }, user.Id, cancellationToken);
            return Error.Unauthorized(InvalidCredentials);
        }

        // CheckPasswordAsync also upgrades hashes created with fewer iterations (rehash on login).
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            var lockedOut = await users.IsLockedOutAsync(user);
            if (lockedOut)
            {
                audit.Add(AuditActions.AccountLockedOut, "User", user.Id.ToString(), actorId: user.Id);
                LogLockedOut(logger, user.Id);
            }

            await audit.WriteAsync(AuditActions.LoginFailed, "User", user.Id.ToString(), new { reason = "bad_password" },
                user.Id, cancellationToken);
            return Error.Unauthorized(InvalidCredentials);
        }

        await users.ResetAccessFailedCountAsync(user);
        return await NextStepAsync(user, mfaVerified: false, client, cancellationToken);
    }

    public async Task<Result<AuthOutcome>> VerifyMfaAsync(string? mfaTicket, MfaVerifyRequest request, ClientContext client,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(client);

        var ticket = mfaTickets.Unprotect(mfaTicket);
        var user = ticket is null ? null : await users.FindByIdAsync(ticket.Value.UserId.ToString());
        if (user is null || !string.Equals(user.SecurityStamp, ticket!.Value.SecurityStamp, StringComparison.Ordinal)
            || !user.IsActive || await users.IsLockedOutAsync(user) || !user.TwoFactorEnabled)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        var usedRecovery = !string.IsNullOrWhiteSpace(request.RecoveryCode);
        var ok = usedRecovery
            ? await mfa.RedeemRecoveryCodeAsync(user, request.RecoveryCode)
            : await mfa.VerifyCodeAsync(user, request.Code);

        if (!ok)
        {
            await users.AccessFailedAsync(user);
            await audit.WriteAsync(AuditActions.MfaFailed, "User", user.Id.ToString(), actorId: user.Id,
                cancellationToken: cancellationToken);
            return Error.Unauthorized(MfaInvalid);
        }

        await users.ResetAccessFailedCountAsync(user);
        if (usedRecovery)
        {
            audit.Add(AuditActions.RecoveryCodeUsed, "User", user.Id.ToString(), actorId: user.Id);
        }

        return await NextStepAsync(user, mfaVerified: true, client, cancellationToken);
    }

    public async Task<Result<MfaSetupResponse>> BeginMfaSetupAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await FindActiveAsync(userId);
        if (user is null)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        if (user.TwoFactorEnabled)
        {
            return Error.Conflict("MFA_ALREADY_ENABLED", "Ask the administrator to reset MFA first.");
        }

        var key = await mfa.ResetKeyAsync(user);
        var formatted = string.Join(' ', key.Chunk(4).Select(c => new string(c)));
        return new MfaSetupResponse(formatted, MfaStore.OtpAuthUri(authOptions.Value.AuthenticatorIssuer, user.UserName!, key));
    }

    public async Task<Result<(MfaEnableResponse Response, AuthSession Session)>> EnableMfaAsync(Guid userId,
        MfaEnableRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindActiveAsync(userId);
        if (user is null)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        if (user.TwoFactorEnabled)
        {
            return Error.Conflict("MFA_ALREADY_ENABLED");
        }

        if (!await mfa.VerifyCodeAsync(user, request.Code))
        {
            return Error.Validation(MfaInvalid, [new FieldError("code", MfaInvalid)]);
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        var codes = await mfa.RegenerateRecoveryCodesAsync(user);

        // Sessions that existed without the second factor end now.
        await users.UpdateSecurityStampAsync(user);
        await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
        audit.Add(AuditActions.MfaEnabled, "User", user.Id.ToString(), actorId: user.Id);

        var next = await NextStepAsync(user, mfaVerified: true, client, cancellationToken);
        if (!next.IsSuccess)
        {
            return next.Error;
        }

        return (new MfaEnableResponse(codes, await ToDtoAsync(user)), next.Value.Session);
    }

    public async Task<Result<AuthOutcome>> ChangePasswordAsync(Guid userId, bool mfaSatisfied, ChangePasswordRequest request,
        ClientContext client, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindActiveAsync(userId);
        if (user is null)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return Error.Validation("PASSWORD_REJECTED", result.Errors.Select(e => new FieldError(
                string.Equals(e.Code, "PasswordMismatch", StringComparison.Ordinal) ? "currentPassword" : "newPassword",
                IdentitySetup.MapErrorCode(e.Code))).ToList());
        }

        // ChangePasswordAsync rotated the security stamp; also end all refresh-token families.
        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
        audit.Add(AuditActions.PasswordChanged, "User", user.Id.ToString(), actorId: user.Id);
        return await NextStepAsync(user, mfaSatisfied && user.TwoFactorEnabled, client, cancellationToken);
    }

    public async Task<Result<AuthOutcome>> RefreshAsync(string? refreshToken, ClientContext client, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        AppUser? user = null;
        string? userRole = null;

        var rotation = await refreshTokens.RotateAsync(refreshToken, async userId =>
        {
            user = await FindActiveAsync(userId);
            if (user is null || await users.IsLockedOutAsync(user) || user.MustChangePassword)
            {
                return null;
            }

            if (user.BlockedByGuardianConsent)
            {
                return null;
            }

            userRole = await RoleOfAsync(user);
            var staff = userRole is Roles.Admin or Roles.Teacher;
            return staff && !user.TwoFactorEnabled ? null : userRole;
        }, client.IpHash, cancellationToken);

        if (rotation.Status != RefreshTokenService.RotationStatus.Rotated || user is null || userRole is null)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        var (access, accessExpires) = accessTokens.Issue(user, userRole, SessionScope.Full, user.TwoFactorEnabled);
        var session = new AuthSession(access, accessExpires, rotation.Next!.Token, rotation.Next.ExpiresAt);
        return new AuthOutcome(new LoginResponse(LoginStatus.Ok, await ToDtoAsync(user, userRole)), session);
    }

    public async Task LogoutAsync(string? refreshToken, Guid? userId, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeByTokenAsync(refreshToken, cancellationToken);
        if (userId is not null)
        {
            await audit.WriteAsync(AuditActions.Logout, "User", userId.ToString(), actorId: userId,
                cancellationToken: cancellationToken);
        }
    }

    public async Task<Result<MeResponse>> GetMeAsync(Guid userId, SessionScope scope, CancellationToken cancellationToken)
    {
        var user = await FindActiveAsync(userId);
        if (user is null)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        var settings = college.Value;
        return new MeResponse(await ToDtoAsync(user), new CollegeInfoDto(settings.Name, settings.TimeZone), scope);
    }

    public async Task<Result<AuthUserDto>> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindActiveAsync(userId);
        if (user is null)
        {
            return Error.Unauthorized(SessionInvalid);
        }

        user.PreferredLanguage = LanguageCodes.ToContentLanguage(request.PreferredLanguage);
        await users.UpdateAsync(user);
        return await ToDtoAsync(user);
    }

    /// <summary>Decides what the user must do next and issues the matching (limited or full) session.</summary>
    private async Task<Result<AuthOutcome>> NextStepAsync(AppUser user, bool mfaVerified, ClientContext client,
        CancellationToken cancellationToken)
    {
        var role = await RoleOfAsync(user);
        if (role is null)
        {
            return Error.Unauthorized(InvalidCredentials);
        }

        if (user.BlockedByGuardianConsent)
        {
            // The password was right, so saying why is no account-enumeration leak; the page tells the student to contact
            // the college office.
            await audit.WriteAsync(AuditActions.LoginBlockedGuardianConsent, "User", user.Id.ToString(), actorId: user.Id,
                cancellationToken: cancellationToken);
            return Error.Forbidden(ComplianceErrors.GuardianConsentRequired);
        }

        if (user.TwoFactorEnabled && !mfaVerified)
        {
            var lifetime = TimeSpan.FromMinutes(authOptions.Value.MfaTicketMinutes);
            var ticket = mfaTickets.Protect(user.Id, user.SecurityStamp ?? string.Empty, lifetime);
            await db.SaveChangesAsync(cancellationToken);
            return new AuthOutcome(new LoginResponse(LoginStatus.MfaRequired),
                new AuthSession(MfaTicket: ticket, MfaTicketExpiresAt: time.GetUtcNow().Add(lifetime)));
        }

        if (user.MustChangePassword)
        {
            return await LimitedAsync(user, role, SessionScope.PasswordChange, LoginStatus.PasswordChangeRequired, mfaVerified,
                cancellationToken);
        }

        if (role is Roles.Admin or Roles.Teacher && !user.TwoFactorEnabled)
        {
            return await LimitedAsync(user, role, SessionScope.MfaEnroll, LoginStatus.MfaEnrollmentRequired, mfaVerified,
                cancellationToken);
        }

        var (access, accessExpires) = accessTokens.Issue(user, role, SessionScope.Full, mfaVerified);
        var refresh = refreshTokens.StartFamily(user, role, client.IpHash);
        user.LastLoginAt = time.GetUtcNow();
        audit.Add(AuditActions.LoginSucceeded, "User", user.Id.ToString(), new { mfa = mfaVerified }, user.Id);
        await users.UpdateAsync(user);
        await db.SaveChangesAsync(cancellationToken);

        return new AuthOutcome(new LoginResponse(LoginStatus.Ok, await ToDtoAsync(user, role)),
            new AuthSession(access, accessExpires, refresh.Token, refresh.ExpiresAt));
    }

    private async Task<Result<AuthOutcome>> LimitedAsync(AppUser user, string role, SessionScope scope, LoginStatus status,
        bool mfaVerified, CancellationToken cancellationToken)
    {
        var (access, expires) = accessTokens.Issue(user, role, scope, mfaVerified);
        await db.SaveChangesAsync(cancellationToken);
        return new AuthOutcome(new LoginResponse(status, await ToDtoAsync(user, role)), new AuthSession(access, expires));
    }

    private async Task<AppUser?> FindActiveAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is { IsActive: true } ? user : null;
    }

    private async Task<string?> RoleOfAsync(AppUser user) => (await users.GetRolesAsync(user)).SingleOrDefault();

    private async Task<AuthUserDto> ToDtoAsync(AppUser user, string? role = null) => new(
        user.Id,
        user.UserName!,
        user.FullName,
        role ?? await RoleOfAsync(user) ?? string.Empty,
        LanguageCodes.FromContentLanguage(user.PreferredLanguage),
        user.TwoFactorEnabled);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Warning, Message = "Account {UserId} locked out after repeated failures")]
    private static partial void LogLockedOut(ILogger logger, Guid userId);
}
