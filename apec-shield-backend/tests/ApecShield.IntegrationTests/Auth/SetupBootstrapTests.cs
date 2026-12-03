using System.Net;
using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Auth;

/// <summary>Single-Admin bootstrap (spec §10 #15). Own database: the flow can run only once.</summary>
public sealed class SetupBootstrapTests(AuthApiFixture fixture) : IClassFixture<AuthApiFixture>
{
    [Fact]
    public async Task Bootstrap_CreatesTheOnlyAdmin_ThenDisappears()
    {
        using var client = await fixture.NewClientAsync();

        (await StatusAsync(client)).ShouldBeTrue();

        using (var wrong = await client.PostAsync("/api/v1/setup/admin", Request("not-the-secret-but-long-enough-0123456789")))
        {
            wrong.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var created = await client.PostAsync("/api/v1/setup/admin", Request(ApecShieldApiFactory.BootstrapSecret)))
        {
            created.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await StatusAsync(client)).ShouldBeFalse();

        // Permanently gone — also for malformed bodies, so nothing about the contract leaks.
        using (var again = await client.PostAsync("/api/v1/setup/admin", Request(ApecShieldApiFactory.BootstrapSecret, "admin2")))
        {
            again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var malformed = await client.PostAsync("/api/v1/setup/admin", new { });
        malformed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static object Request(string secret, string userName = "admin") => new
    {
        bootstrapSecret = secret,
        userName,
        fullName = "Platform Administrator",
        password = AuthApiFixture.Password,
    };

    private static async Task<bool> StatusAsync(ApiClient client)
    {
        using var response = await client.GetAsync("/api/v1/setup/status");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await ApiClient.JsonAsync(response)).GetProperty("setupRequired").GetBoolean();
    }
}
