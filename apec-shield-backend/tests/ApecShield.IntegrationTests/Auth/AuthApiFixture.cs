using System.Net;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Identity.Mfa;
using ApecShield.IntegrationTests.Infrastructure;
using ApecShield.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.IntegrationTests.Auth;

/// <summary>A migrated throw-away database plus an API host that uses it.</summary>
public class AuthApiFixture : IAsyncLifetime
{
    public const string Password = "Kq7!vR2#mZp9xW";

    private readonly SqlServerDatabaseFixture _database = new();

    public HostFactory Factory { get; private set; } = null!;

    public SqlServerDatabaseFixture Database => _database;

    public virtual async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        Factory = CreateFactory(_database.ConnectionString);
    }

    public virtual async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>Creates the API host; override to add settings or replace services.</summary>
    protected virtual HostFactory CreateFactory(string connectionString) => new(connectionString);

    public Task<ApiClient> NewClientAsync() => ApiClient.CreateAsync(Factory);

    /// <summary>Creates an account directly through Identity (all password rules apply).</summary>
    public async Task<AppUser> CreateUserAsync(string userName, string role, bool mustChangePassword = false)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            FullName = $"Test {role}",
            MustChangePassword = mustChangePassword,
            LockoutEnabled = true,
        };
        (await users.CreateAsync(user, Password)).Succeeded.ShouldBeTrue();
        (await users.AddToRoleAsync(user, role)).Succeeded.ShouldBeTrue();
        return user;
    }

    public async Task<ApiClient> LoginAsync(string userName, string password = Password)
    {
        var client = await NewClientAsync();
        using var response = await client.PostAsync("/api/v1/auth/login", new { userName, password });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return client;
    }

    /// <summary>Creates a teacher and returns a client with a full (MFA-verified) teacher session.</summary>
    public async Task<(AppUser User, ApiClient Client)> CreateTeacherSessionAsync(string userName)
    {
        var user = await CreateUserAsync(userName, ApecShield.Application.Common.Abstractions.Roles.Teacher);
        var client = await LoginAsync(userName);
        await EnrollMfaAsync(client, ServerNow());
        return (user, client);
    }

    /// <summary>Bootstraps the single Admin, enrolls TOTP and returns a client with a full Admin session.</summary>
    public async Task<ApiClient> CreateAdminSessionAsync(string userName = "admin")
    {
        var client = await NewClientAsync();
        using (var setup = await client.PostAsync("/api/v1/setup/admin", new
               {
                   bootstrapSecret = ApecShieldApiFactory.BootstrapSecret,
                   userName,
                   fullName = "Platform Administrator",
                   password = Password,
               }))
        {
            setup.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using (var login = await client.PostAsync("/api/v1/auth/login", new { userName, password = Password }))
        {
            (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("MfaEnrollmentRequired");
        }

        await EnrollMfaAsync(client, ServerNow());
        return client;
    }

    /// <summary>The host's clock (a <c>FakeTimeProvider</c> in fixtures that move time): TOTP codes must match it.</summary>
    public DateTimeOffset ServerNow() => Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();

    public static async Task<IReadOnlyList<string>> EnrollMfaAsync(ApiClient client, DateTimeOffset? serverNow = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        using var setup = await client.PostAsync("/api/v1/auth/mfa/setup");
        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sharedKey = (await ApiClient.JsonAsync(setup)).GetProperty("sharedKey").GetString()!;

        using var enable = await client.PostAsync("/api/v1/auth/mfa/enable", new { code = CurrentCode(sharedKey, serverNow) });
        enable.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await ApiClient.JsonAsync(enable);
        return body.GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!).ToList();
    }

    public static string CurrentCode(string sharedKey, DateTimeOffset? now = null) =>
        Totp.Compute(Base32.Decode(sharedKey), Totp.StepAt(now ?? DateTimeOffset.UtcNow));

    public sealed class HostFactory(
        string connectionString,
        IReadOnlyDictionary<string, string?>? extraSettings = null,
        Action<IServiceCollection>? configureServices = null) : ApecShieldApiFactory
    {
        protected override IDictionary<string, string?> TestSettings
        {
            get
            {
                var settings = base.TestSettings;
                settings["ConnectionStrings:ApecShield"] = connectionString;
                foreach (var (key, value) in extraSettings ?? new Dictionary<string, string?>(StringComparer.Ordinal))
                {
                    settings[key] = value;
                }

                return settings;
            }
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            if (configureServices is not null)
            {
                builder.ConfigureTestServices(configureServices);
            }
        }
    }
}
