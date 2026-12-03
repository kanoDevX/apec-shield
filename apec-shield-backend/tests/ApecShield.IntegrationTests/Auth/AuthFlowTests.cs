using System.Net;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Infrastructure.Identity;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.IntegrationTests.Auth;

/// <summary>Cookie sessions, CSRF, throttling, lockout, refresh rotation and MFA enforcement (backend prompt 03).</summary>
public sealed class AuthFlowTests(AuthApiFixture fixture) : IClassFixture<AuthApiFixture>
{
    [Fact]
    public async Task Login_SetsHardenedCookies_AndNeverReturnsTokensInTheBody()
    {
        await fixture.CreateUserAsync("cookie.student", Roles.Student);
        using var client = await fixture.NewClientAsync();

        using var response = await client.PostAsync("/api/v1/auth/login", new { userName = "cookie.student", password = AuthApiFixture.Password });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("\"status\":\"Ok\"");

        var setCookies = ApiClient.SetCookieHeaders(response).ToList();
        foreach (var name in new[] { "as_access", "as_refresh" })
        {
            var header = setCookies.Single(h => h.StartsWith(name + "=", StringComparison.Ordinal)).ToLowerInvariant();
            header.ShouldContain("httponly");
            header.ShouldContain("secure");
            header.ShouldContain("samesite=strict");
            header.ShouldNotContain("domain=");
            body.ShouldNotContain(client.Cookies[name]);
        }

        setCookies.Single(h => h.StartsWith("as_refresh=", StringComparison.Ordinal)).ShouldContain("path=/api/v1/auth");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();

        using var me = await client.GetAsync("/api/v1/auth/me");
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(me)).GetProperty("user").GetProperty("userName").GetString().ShouldBe("cookie.student");
    }

    [Fact]
    public async Task UnsafeRequest_WithoutCsrfHeader_IsRejected()
    {
        using var client = await fixture.NewClientAsync();
        client.SendCsrfHeader = false;

        using var response = await client.PostAsync("/api/v1/auth/login", new { userName = "nobody", password = "irrelevant-123" });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe("CSRF_TOKEN_INVALID");
    }

    [Fact]
    public async Task UnsafeRequest_WithForeignCsrfToken_IsRejected()
    {
        using var victim = await fixture.NewClientAsync();
        using var attacker = await fixture.NewClientAsync();
        attacker.SetCookie("XSRF-TOKEN", victim.Cookies["XSRF-TOKEN"]); // token not paired with the cookie token

        using var response = await attacker.PostAsync("/api/v1/auth/logout");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnknownUserAndWrongPassword_GiveTheSameAnswer()
    {
        await fixture.CreateUserAsync("enum.student", Roles.Student);
        using var client = await fixture.NewClientAsync();

        using var unknown = await client.PostAsync("/api/v1/auth/login", new { userName = "does.not.exist", password = "Wrong-password-1" });
        using var wrong = await client.PostAsync("/api/v1/auth/login", new { userName = "enum.student", password = "Wrong-password-1" });

        unknown.StatusCode.ShouldBe(wrong.StatusCode);
        (await ApiClient.JsonAsync(unknown)).GetProperty("code").GetString().ShouldBe("INVALID_CREDENTIALS");
        (await ApiClient.JsonAsync(wrong)).GetProperty("code").GetString().ShouldBe("INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task SixthWrongPassword_IsThrottled_AndAccountIsLockedAfterFive()
    {
        var user = await fixture.CreateUserAsync("lock.student", Roles.Student);
        using var client = await fixture.NewClientAsync();

        for (var i = 0; i < 5; i++)
        {
            using var attempt = await client.PostAsync("/api/v1/auth/login", new { userName = "lock.student", password = "Wrong-password-1" });
            (await ApiClient.JsonAsync(attempt)).GetProperty("code").GetString().ShouldBe("INVALID_CREDENTIALS");
        }

        using var sixth = await client.PostAsync("/api/v1/auth/login", new { userName = "lock.student", password = AuthApiFixture.Password });
        sixth.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        sixth.Headers.RetryAfter.ShouldNotBeNull();

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        (await users.IsLockedOutAsync((await users.FindByIdAsync(user.Id.ToString()))!)).ShouldBeTrue();
    }

    [Fact]
    public async Task RefreshTokenReuse_RevokesTheWholeFamily()
    {
        await fixture.CreateUserAsync("refresh.student", Roles.Student);
        using var client = await fixture.LoginAsync("refresh.student");
        var original = client.Cookies["as_refresh"];

        using (var rotated = await client.PostAsync("/api/v1/auth/refresh"))
        {
            rotated.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var current = client.Cookies["as_refresh"];
        current.ShouldNotBe(original, StringComparer.Ordinal);

        // An attacker replays the stolen, already rotated token.
        using var attacker = await fixture.NewClientAsync();
        attacker.SetCookie("as_refresh", original);
        using (var replay = await attacker.PostAsync("/api/v1/auth/refresh"))
        {
            replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        // The legitimate holder of the newest token is logged out too.
        using var legitimate = await client.PostAsync("/api/v1/auth/refresh");
        legitimate.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken_AndClearsCookies()
    {
        await fixture.CreateUserAsync("logout.student", Roles.Student);
        using var client = await fixture.LoginAsync("logout.student");
        var refresh = client.Cookies["as_refresh"];

        using (var logout = await client.PostAsync("/api/v1/auth/logout"))
        {
            logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        client.Cookies.ContainsKey("as_access").ShouldBeFalse();
        client.SetCookie("as_refresh", refresh);
        using var reuse = await client.PostAsync("/api/v1/auth/refresh");
        reuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TeacherWithoutMfa_CanOnlyEnroll()
    {
        await fixture.CreateUserAsync("mfa.teacher", Roles.Teacher);
        using var client = await fixture.NewClientAsync();

        using (var login = await client.PostAsync("/api/v1/auth/login", new { userName = "mfa.teacher", password = AuthApiFixture.Password }))
        {
            (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("MfaEnrollmentRequired");
        }

        using (var preferences = await client.PatchAsync("/api/v1/auth/me/preferences", new { preferredLanguage = "ru" }))
        {
            preferences.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var admin = await client.GetAsync("/api/v1/admin/overview"))
        {
            admin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        client.Cookies.ContainsKey("as_refresh").ShouldBeFalse(); // limited sessions cannot be extended

        var recoveryCodes = await AuthApiFixture.EnrollMfaAsync(client);
        recoveryCodes.Count.ShouldBe(10);

        using var after = await client.PatchAsync("/api/v1/auth/me/preferences", new { preferredLanguage = "ru" });
        after.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task StaffLogin_AfterEnrollment_RequiresSecondFactor_AndAcceptsRecoveryCodeOnce()
    {
        await fixture.CreateUserAsync("second.teacher", Roles.Teacher);
        using (var enroll = await fixture.LoginAsync("second.teacher"))
        {
            var codes = await AuthApiFixture.EnrollMfaAsync(enroll);
            using var client = await fixture.NewClientAsync();

            using (var login = await client.PostAsync("/api/v1/auth/login", new { userName = "second.teacher", password = AuthApiFixture.Password }))
            {
                (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("MfaRequired");
                client.Cookies.ContainsKey("as_access").ShouldBeFalse();
            }

            using (var verify = await client.PostAsync("/api/v1/auth/mfa/verify", new { recoveryCode = codes[0] }))
            {
                verify.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await ApiClient.JsonAsync(verify)).GetProperty("status").GetString().ShouldBe("Ok");
            }

            using var second = await fixture.NewClientAsync();
            (await second.PostAsync("/api/v1/auth/login", new { userName = "second.teacher", password = AuthApiFixture.Password })).Dispose();

            using var reused = await second.PostAsync("/api/v1/auth/mfa/verify", new { recoveryCode = codes[0] });
            reused.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task TemporaryPassword_GivesPasswordChangeOnlySession()
    {
        await fixture.CreateUserAsync("temp.student", Roles.Student, mustChangePassword: true);
        using var client = await fixture.NewClientAsync();

        using (var login = await client.PostAsync("/api/v1/auth/login", new { userName = "temp.student", password = AuthApiFixture.Password }))
        {
            (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("PasswordChangeRequired");
        }

        using (var blocked = await client.PatchAsync("/api/v1/auth/me/preferences", new { preferredLanguage = "kk" }))
        {
            blocked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var change = await client.PostAsync("/api/v1/auth/change-password",
                   new { currentPassword = AuthApiFixture.Password, newPassword = "Nw8$tLp4@qRz6v" }))
        {
            change.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(change)).GetProperty("status").GetString().ShouldBe("Ok");
        }

        using var allowed = await client.PatchAsync("/api/v1/auth/me/preferences", new { preferredLanguage = "kk" });
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AnonymousRequest_ToProtectedEndpoint_Is401()
    {
        using var client = await fixture.NewClientAsync();
        using var response = await client.GetAsync("/api/v1/admin/overview");
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
