using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Auth;

/// <summary>Login, MFA, password and session management (implemented with ASP.NET Core Identity).</summary>
public interface IAuthService
{
    Task<Result<AuthOutcome>> LoginAsync(LoginRequest request, ClientContext client, CancellationToken cancellationToken);

    /// <summary>Second factor for the user identified by the <c>as_mfa</c> ticket.</summary>
    Task<Result<AuthOutcome>> VerifyMfaAsync(string? mfaTicket, MfaVerifyRequest request, ClientContext client,
        CancellationToken cancellationToken);

    Task<Result<MfaSetupResponse>> BeginMfaSetupAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Confirms enrollment with a first code; returns recovery codes and a full session.</summary>
    Task<Result<(MfaEnableResponse Response, AuthSession Session)>> EnableMfaAsync(Guid userId, MfaEnableRequest request,
        ClientContext client, CancellationToken cancellationToken);

    /// <summary>Changes the password, revokes every other session and returns the next step.</summary>
    Task<Result<AuthOutcome>> ChangePasswordAsync(Guid userId, bool mfaSatisfied, ChangePasswordRequest request,
        ClientContext client, CancellationToken cancellationToken);

    /// <summary>Rotates the refresh token (reuse revokes the whole family).</summary>
    Task<Result<AuthOutcome>> RefreshAsync(string? refreshToken, ClientContext client, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, Guid? userId, CancellationToken cancellationToken);

    Task<Result<MeResponse>> GetMeAsync(Guid userId, SessionScope scope, CancellationToken cancellationToken);

    Task<Result<AuthUserDto>> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest request, CancellationToken cancellationToken);
}
