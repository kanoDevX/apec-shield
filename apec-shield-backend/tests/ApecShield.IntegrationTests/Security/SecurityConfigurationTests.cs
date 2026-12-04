using System.Buffers.Binary;
using System.Net;
using ApecShield.Application.Features.Setup;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Identity.Passwords;
using ApecShield.Infrastructure.Options;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace ApecShield.IntegrationTests.Security;

/// <summary>Spec §10 #08 #12 #19 and the "additional" lockout rule, verified on the configured host.</summary>
public sealed class SecurityConfigurationTests(ApecShieldApiFactory factory) : IClassFixture<ApecShieldApiFactory>
{
    [Fact]
    public void Passwords_AreHashedWithPbkdf2Sha512_AtLeast600kIterations()
    {
        var hasher = factory.Services.GetRequiredService<IPasswordHasher<AppUser>>();

        var hash = Convert.FromBase64String(hasher.HashPassword(new AppUser { UserName = "x" }, "Kq7!vR2#mZp9xW"));

        hash[0].ShouldBe((byte)0x01, "Identity v3 format");
        BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(1)).ShouldBe(2u, "PRF 2 = HMAC-SHA512");
        BinaryPrimitives.ReadUInt32BigEndian(hash.AsSpan(5)).ShouldBeGreaterThanOrEqualTo(600_000u);
    }

    [Fact]
    public void PasswordPolicy_NeedsTenCharacters_RejectsCommonPasswords_AndLocksOutAfterFiveFailures()
    {
        var identity = factory.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;

        identity.Password.RequiredLength.ShouldBeGreaterThanOrEqualTo(10);
        identity.Lockout.MaxFailedAccessAttempts.ShouldBe(5);
        identity.Lockout.DefaultLockoutTimeSpan.ShouldBe(TimeSpan.FromMinutes(15));
        foreach (var common in new[] { "P@ssw0rd2025!", "Qwerty12345", "Password1234" })
        {
            CommonPasswordValidator.IsCommon(common).ShouldBeTrue(common);
        }

        CommonPasswordValidator.IsCommon("Kq7!vR2#mZp9xW").ShouldBeFalse();
    }

    [Fact]
    public void AccessTokens_AreShortLived_AndFullyValidated()
    {
        var bearer = factory.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        var validation = bearer.TokenValidationParameters;

        validation.ValidAlgorithms.ShouldBe([SecurityAlgorithms.HmacSha256]);
        validation.ValidateIssuer.ShouldBeTrue();
        validation.ValidateAudience.ShouldBeTrue();
        validation.ValidateLifetime.ShouldBeTrue();
        validation.ValidateIssuerSigningKey.ShouldBeTrue();
        validation.RequireSignedTokens.ShouldBeTrue();
        validation.RequireExpirationTime.ShouldBeTrue();
        factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value.AccessTokenMinutes.ShouldBeLessThanOrEqualTo(10);
    }

    [Fact]
    public async Task UnhandledException_IsAProblemWithoutDetails_OutsideDevelopment()
    {
        using var throwing = new ThrowingFactory();
        using var client = throwing.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        using var response = await client.GetAsync(new Uri("/api/v1/setup/status", UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        body.ShouldContain("INTERNAL_ERROR");
        body.ShouldNotContain(ThrowingFactory.Message);
        body.ShouldNotContain("InvalidOperationException");
        body.ShouldNotContain(" at ");
    }

    /// <summary>The setup-status endpoint (anonymous) fails with an internal error that must not reach the client.</summary>
    private sealed class ThrowingFactory : ApecShieldApiFactory
    {
        public const string Message = "boom-internal-detail-5e1f";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            var setup = Substitute.For<ISetupService>();
            setup.IsSetupRequiredAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException(Message));
            builder.ConfigureServices(services => services.AddScoped(_ => setup));
        }
    }
}
