using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;

namespace ApecShield.Api.Security;

/// <summary>
/// Authorization policies. The fallback policy (applied to every endpoint without its own
/// policy) requires a <see cref="SessionClaims.IsFullSession">full session</see>, so limited
/// sessions reach only the endpoints that opt in below.
/// </summary>
internal static class AuthPolicies
{
    /// <summary>A full session of any role (same rule as the fallback policy, stated explicitly on shared endpoints).</summary>
    public const string FullSession = "FullSession";

    /// <summary>Any valid access token, including limited sessions (e.g. <c>GET /auth/me</c>).</summary>
    public const string AnySession = "AnySession";

    /// <summary>A full session or a <c>password_change</c> limited session.</summary>
    public const string PasswordChange = "PasswordChange";

    /// <summary>A staff full session or an <c>mfa_enroll</c> limited session.</summary>
    public const string MfaEnrollment = "MfaEnrollment";

    public const string AdminOnly = "AdminOnly";
    public const string TeacherOnly = "TeacherOnly";
    public const string StudentOnly = "StudentOnly";

    public static void Configure(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.IsFullSession())
            .Build();

        options.AddPolicy(FullSession, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.IsFullSession()));

        options.AddPolicy(AnySession, policy => policy.RequireAuthenticatedUser());

        options.AddPolicy(PasswordChange, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context =>
                context.User.IsFullSession() || context.User.Scope() == SessionScope.PasswordChange));

        options.AddPolicy(MfaEnrollment, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context =>
                context.User.Scope() == SessionScope.MfaEnroll
                || (context.User.IsFullSession() && context.User.IsStaff())));

        options.AddPolicy(AdminOnly, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.IsFullSession() && context.User.HasRole(Roles.Admin)));

        options.AddPolicy(TeacherOnly, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.IsFullSession() && context.User.HasRole(Roles.Teacher)));

        options.AddPolicy(StudentOnly, policy => policy
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.User.IsFullSession() && context.User.HasRole(Roles.Student)));
    }
}
