using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Auth;

/// <summary><see cref="AuthApiFixture"/> with a bootstrapped Admin and a full (MFA) Admin session.</summary>
public sealed class AdminApiFixture : AuthApiFixture
{
    public ApiClient Admin { get; private set; } = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        Admin = await CreateAdminSessionAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        Admin.Dispose();
        await base.DisposeAsync();
    }
}
